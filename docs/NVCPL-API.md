# NvCpl.dll RTX Video API reference

Observed on **NVIDIA app 11.0.9.585** on 2026-11-29. Undocumented. Each fact is marked:

- **Observed**: seen directly in a runtime capture or a standalone test.
- **Inferred**: interpretation of observed data, not independently confirmed.

## The library

| | |
| --- | --- |
| File | `C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl\NvCpl.dll` (8.7 MB, 383 exports, x64) |
| SHA-256 | `a7703de492d47d4e75d6f77e7350a860b927f35be719b5e78a94e4d50d236da1` (11.0.9.585) |
| | `dbc1c18ac844913d3be185356c235c912c14d050ef2e15eb5744d61d0563c74d` (11.0.9.603, 2026-12-12: same IDs and layouts, reads and writes checked on hardware) |
| Not this one | `C:\Windows\System32\nvcpl.dll` (the driver's copy) lacks the `VIDEO_SUPER_RESOLUTION_*` settings |
| Loaded by | `NVIDIA App.exe` / `NVIDIA Overlay.exe` through `CEF\plugins\Base\NvCplDisplayPlugin.dll` |

It loads companion files from its own folder, so add that folder to the DLL search path before loading it.

## Calls

All functions return `int`, where 0 means success. Windows x64 calling convention.

| Function | Arguments | Notes |
| --- | --- | --- |
| `NvCplApiIsUxdServiceRunning` | `(void* out)` | Writes 1 to `out[0]` when NVIDIA's service is running. **Observed** |
| `NvCplApiInit` | `(0, 0, void* buf, 0)` | `buf` is a ≥16-byte scratch buffer; Init zeroes `buf+8`. Called once per plugin, so likely reference-counted. **Observed** |
| `NvCplApiGetSetting` | `(uint32 scope=1, void* target, uint32 id, void* value, uint32 size)` | **Observed** |
| `NvCplApiSetSetting` | same as Get | Takes effect for reads at once: a `0x317` write was visible to another process's session before Execute (**observed** 2026-12-06, test plan 9.1). So it does not stage values until Execute, at least as far as reads show. Whether the driver applies the change to video before Execute was not tested (no video was playing) |
| `NvCplApiExecute` | `(0x10000, 0, 0xFFFFFFFF, 0x181)` | Commit; the app sends this on *Apply*. **Observed**. What it adds is unknown: the value is readable before it (see SetSetting). The library still sends it after every write, as the NVIDIA app does |
| `NvCplApiClose` | `(0)` | **Observed** |

- **`scope`:** always `1` in every captured call. Meaning **inferred** (system scope).
- **`target`:** the plugin passes a stack struct whose first 8 bytes are zero; passing 64 zero bytes works. Meaning **inferred** (global / all displays).

## Settings

Names come from strings in `NvCpl.dll`. The mapping from name to ID is **inferred** from the values seen.

| ID | Size | Name (inferred) | Layout and values |
| --- | --- | --- | --- |
| `0x315` | 20 | `VIDEO_SUPER_RESOLUTION_INFO` | `[0]` supported, `[1]` current value. **Observed**. `[2]` read 4 while VSR was processing video and 0 otherwise, the same as `0x316` (**observed** 2026-12-02); that it is a copy of the status is **inferred** |
| `0x316` | 4 | `VIDEO_SUPER_RESOLUTION_STATUS` | 0 while nothing was playing, and 0 during a 144p video VSR did not process. **4 while VSR on Auto processed a 720p video** full screen on a 3840×2160 display (indicator shown, GPU load up). **Observed** 2026-12-02. **The value is the quality level in use, observed** 2026-12-06: with a 1080p video playing in Firefox, it followed quality 1, 2, 3 and 4 within a second of each change, read 4 under Auto (the level Auto picked), and went to 0 within seconds of pausing. The NVIDIA app showed "Status: Active" exactly while it was nonzero |
| `0x317` | 4 | `VIDEO_SUPER_RESOLUTION_VALUE` | `0` off, `1`–`4` quality, `5` auto. Set and readback **observed** |
| `0x318` | 48 | `VIDEO_TRUE_HDR_INFO` | See below |
| `0x319` | 4 | `VIDEO_HDR_STATUS` | Polled by the app while on the Video page. 0 while RTX HDR was off, and 0 with RTX HDR on and no video (2026-12-06 10:27). **1 while RTX HDR processed a 1080p video in Firefox**, set the moment RTX HDR was turned on with the video on screen, back to 0 when it was turned off and when the video was paused (12:50:15, together with `0x316`); the NVIDIA app's "Status: Active" agreed. **Observed** 2026-12-06. Values other than 0 and 1 not seen |
| `0x32F` | 4 | `VIDEO_SUPER_RESOLUTION_GPU_UTIL` | The VSR panel's "GPU priority": `0` Low, `1` Medium, `2` High. **Observed** 2026-12-06 (user set each in the NVIDIA app while `watch_flags.py` read the value). The UI calls it `SetSuperResolutionGpuUtilization`. Set by the app alongside VSR changes; not needed to toggle |
| `0x330` | 4 | `VSR_HDR_FLAGS` | Bit flags shared by VSR and HDR. `0x100` = VSR "Show status indicator of video", `0x001` = RTX HDR "Show status indicator of video": both **observed** (2026-11-29, user ticked each checkbox off and on in the NVIDIA app while `research/probes/watch_flags.py` read the value). The web UI also sends `disableVSROnGameLaunch` and `disableHDROnGameLaunch` through the same calls; their bits are unknown. Not needed to toggle VSR or HDR |
| `0x324`, `0x336` | 4 / 1 | unknown | Read once at app startup |

### `0x318`: RTX HDR (12 dwords)

| Dword | Read | Written by the app | Meaning |
| --- | --- | --- | --- |
| 0 | 1 | 0 | supported (read only) |
| **1** | 0/1 | **0/1** | **enabled** |
| 2 | 0 | 0 | error code, read as the UI's `HdrErrorCodeInfo`. 0 success and 2 Windows HDR off are **observed** (2026-12-06: 2 while Windows HDR was off, 0 again after it was back on). 1 no HDR display and 3 Surround on are **inferred** (from the UI's field names, not seen) |
| 3 | 0/1 | 0 | follows `0x319`: 1 while RTX HDR processed video, else 0 (**observed** 2026-12-06). That it is the UI's `hdrStatus` field is **inferred**. Writes send 0, as the NVIDIA app does |
| 4 | 690 | 684 → 690 | peak brightness (nits), slider range dword 9 to dword 8 |
| 5 | 50 | 50 | middle grey (nits), slider range 10–100 |
| 6 | 100 | 100 | contrast: the UI shows this minus 100, slider range −100…100 |
| 7 | 100 | 100 | saturation: likewise, −100…100 |
| 8 | 690 | 0 | peak brightness max (read only). Depends on the display: 690 on the first test display, 1000 on a new TV (2026-12-06). Dropped to 800 while Windows HDR was off (observed 2026-12-06) |
| 9 | 400 | 0 | peak brightness min (read only) |
| 10, 11 | 0 | 0 | unused |

To toggle: read it, copy dwords 4–7 into a zeroed 48-byte buffer, set dword 1, write it, then Execute. That's what `NvCplApi.SetHdr` does, and it mirrors the app's own writes.

To change the sliders, `NvCplApi.SetHdrLevels` builds the same buffer with dword 1 copied from the current value and new dwords 4–7. Peak brightness written this way is **observed** to work (2026-11-29): the user moved the slider in VSR Tray and the NVIDIA app showed the new value. Middle grey, contrast and saturation writes are untested, and none of these writes has been compared with a capture of the app.

**Slider limits (from the UI source):** these come from `www\main.*.js` (webpack module 75831) and `www\427.*.js` (`HdrDialogComponent`) in NVIDIA app 11.0.9.585. They are **observed** in the code, not in a runtime capture.

| Constant | Value | Used for |
| --- | --- | --- |
| `_1` | 100 | offset: `contrast = hdrContrast − 100`, `saturation = hdrSaturation − 100`, added back on write |
| `oE` / `Yx` | 10 / 100 | middle grey min / max |
| `Zo` / `D6` | −100 / 100 | contrast and saturation min / max |
| `lz` | 1 | step for every slider |
| `IR` | 400 | the peak brightness slider is shown only when the max is above this |

Peak brightness uses the min and max the driver reports (dwords 9 and 8).

The max (dword 8) follows the peak luminance Windows reports for the display. **Observed** on 2026-11-29: dword 8 dropped from 690 to 480, and DXGI `MaxLuminance` for the display was also 480. That matched the 480-nit Windows HDR Calibration profile then assigned to it. Peak brightness (dword 4) can't go above the max, so changing the colour profile changes the slider range in both apps.

### `0x330`: status indicators

VSR Tray reads `0x330`, sets or clears only the one indicator bit, writes it back and calls Execute. Every other bit is left as it was.

## What the NVIDIA app sends on Apply

| Feature | Sequence |
| --- | --- |
| VSR | `Set 0x317`, `Set 0x32F`, `Set 0x330`, and about 2 s later `Execute` |
| HDR | `Set 0x318`, `Set 0x330`, then `Execute` |

HDR sliders: the NVIDIA app applies changes while the slider is dragged, not only on release (`watch_flags.py` saw `0x318[6]` pass through 36, 102, 110, 105, 101, 99, 100 during one drag, 2026-12-06; seen through the values, not a call capture). VSR Tray writes once, on release.

VSR Tray sends only the value setting and Execute. A VSR toggle verified this way, and the user confirmed both toggles work.

## UI-side names (for re-tracing)

The web UI (`NVIDIA app\www\main.*.js`) sends bridge commands of the form `{legacyCommand: "QUERY_IPC_EXTENSION_MESSAGE", system: "CrimsonNative", module: "NvCplDisplayPlugin", method: ...}`:

- **VSR:** `GetSuperResolutionInfo`, `SetSuperResolutionValue {superResolutionValue}`, `SetSuperResolutionGpuUtilization`, `SetRTXVSRFlags`
- **HDR:** `GetHDRInfo`, `SetHDRInfo {HDRInfoValue:{...}}`, `SetRTXHDRFlags`
- **Commit / cancel:** `CommitState` / `CancelState`
