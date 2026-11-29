# NvCpl.dll RTX Video API reference

Observed on **NVIDIA app 11.0.9.585** on 2026-11-29. Undocumented. Each fact is marked:

- **Observed**: seen directly in a runtime capture or a standalone test.
- **Inferred**: interpretation of observed data, not independently confirmed.

## The library

| | |
|---|---|
| File | `C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl\NvCpl.dll` (8.7 MB, 383 exports, x64) |
| SHA-256 | `a7703de492d47d4e75d6f77e7350a860b927f35be719b5e78a94e4d50d236da1` |
| Not this one | `C:\Windows\System32\nvcpl.dll` (the driver's copy) lacks the `VIDEO_SUPER_RESOLUTION_*` settings |
| Loaded by | `NVIDIA App.exe` / `NVIDIA Overlay.exe` through `CEF\plugins\Base\NvCplDisplayPlugin.dll` |

It loads companion files from its own folder, so add that folder to the DLL search path before loading it.

## Calls

All functions return `int`, where 0 means success. Windows x64 calling convention.

| Function | Arguments | Notes |
|---|---|---|
| `NvCplApiIsUxdServiceRunning` | `(void* out)` | Writes 1 to `out[0]` when NVIDIA's service is running. **Observed** |
| `NvCplApiInit` | `(0, 0, void* buf, 0)` | `buf` is a ≥16-byte scratch buffer; Init zeroes `buf+8`. Called once per plugin, so likely reference-counted. **Observed** |
| `NvCplApiGetSetting` | `(uint32 scope=1, void* target, uint32 id, void* value, uint32 size)` | **Observed** |
| `NvCplApiSetSetting` | same as Get | Changes are staged until Execute. **Observed** (staging is **inferred**) |
| `NvCplApiExecute` | `(0x10000, 0, 0xFFFFFFFF, 0x181)` | Commit; the app sends this on *Apply*. **Observed** |
| `NvCplApiClose` | `(0)` | **Observed** |

- **`scope`:** always `1` in every captured call. Meaning **inferred** (system scope).
- **`target`:** the plugin passes a stack struct whose first 8 bytes are zero; passing 64 zero bytes works. Meaning **inferred** (global / all displays).

## Settings

Names come from strings in `NvCpl.dll`. The mapping from name to ID is **inferred** from the values seen.

| ID | Size | Name (inferred) | Layout and values |
|---|---|---|---|
| `0x315` | 20 | `VIDEO_SUPER_RESOLUTION_INFO` | `[0]` supported, `[1]` current value. **Observed** |
| `0x316` | 4 | `VIDEO_SUPER_RESOLUTION_STATUS` | 0 while nothing was playing. "Nonzero = active" is **inferred** |
| `0x317` | 4 | `VIDEO_SUPER_RESOLUTION_VALUE` | `0` off, `1`–`4` quality, `5` auto. Set and readback **observed** |
| `0x318` | 48 | `VIDEO_TRUE_HDR_INFO` | See below |
| `0x319` | 4 | `VIDEO_HDR_STATUS` | Polled by the app while on the Video page; 0 while nothing was playing |
| `0x32F` | 4 | `VIDEO_SUPER_RESOLUTION_GPU_UTIL` | 0 seen. Set by the app alongside VSR changes; not needed to toggle |
| `0x330` | 4 | `VSR_HDR_FLAGS` | 0x100 and later 0x101 seen. Likely the "disable on game launch" / indicator bits. Not needed to toggle |
| `0x324`, `0x336` | 4 / 1 | unknown | Read once at app startup |

### `0x318`: RTX HDR (12 dwords)

| Dword | Read | Written by the app | Meaning |
|---|---|---|---|
| 0 | 1 | 0 | supported (read only) |
| **1** | 0/1 | **0/1** | **enabled** |
| 2, 3 | 0 | 0 | probably error code / status (from the UI's JSON field order) |
| 4 | 690 | 684 → 690 | peak brightness (nits) |
| 5 | 50 | 50 | middle gray |
| 6 | 100 | 100 | contrast (the UI shows this value minus an offset) |
| 7 | 100 | 100 | saturation (likewise) |
| 8 | 690 | 0 | peak brightness max (read only) |
| 9 | 400 | 0 | peak brightness min (read only) |
| 10, 11 | 0 | 0 | unused |

To toggle: read it, copy dwords 4–7 into a zeroed 48-byte buffer, set dword 1, write it, then Execute. That's what `NvCplApi.SetHdr` does, and it mirrors the app's own writes.

## What the NVIDIA app sends on Apply

| Feature | Sequence |
|---|---|
| VSR | `Set 0x317`, `Set 0x32F`, `Set 0x330`, and about 2 s later `Execute` |
| HDR | `Set 0x318`, `Set 0x330`, then `Execute` |

RtxVideoTray sends only the value setting and Execute. A VSR toggle verified this way, and the user confirmed both toggles work.

## UI-side names (for re-tracing)

The web UI (`NVIDIA app\www\main.*.js`) sends bridge commands of the form `{legacyCommand: "QUERY_IPC_EXTENSION_MESSAGE", system: "CrimsonNative", module: "NvCplDisplayPlugin", method: ...}`:

- **VSR:** `GetSuperResolutionInfo`, `SetSuperResolutionValue {superResolutionValue}`, `SetSuperResolutionGpuUtilization`, `SetRTXVSRFlags`
- **HDR:** `GetHDRInfo`, `SetHDRInfo {HDRInfoValue:{...}}`, `SetRTXHDRFlags`
- **Commit / cancel:** `CommitState` / `CancelState`
