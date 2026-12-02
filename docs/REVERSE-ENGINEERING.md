# How the API was found, and how to find it again

This records how the RTX Video settings API was worked out on 2026-11-29 (NVIDIA app 11.0.9.585). The goal is that the next time an NVIDIA app update breaks RtxVideoTray, the IDs can be recovered in well under an hour.

**Short version:** follow the toggle from the web UI → the plugin DLL → `NvCpl.dll`. Then attach Frida to the running NVIDIA app, flip the toggle by hand, and read the setting IDs and values straight out of the `NvCplApiSetSetting` arguments.

## Tools used

| Tool | Used for | Notes |
| --- | --- | --- |
| Plain text search (Python, `grep`) | Minified JS bundles, DLL strings | Enough for the UI layer. A regex with `.{0,250}` context on a 5 MB single-line bundle hung, so use `str.find` ([research/tools/ctx.py](../research/tools/ctx.py)) |
| [REA](https://github.com/morluto/rea) MCP tools | PE import/export inventory (`inspect_pe_imports`, `inspect_native_exports`), `open_binary` | Decompilation needs Ghidra 12.2+ with JDK 21, which wasn't installed. It wasn't needed in the end |
| Frida 17.28.1 (`pip install --user frida-tools`) | Runtime hooks: the decisive step | Runs unelevated: the NVIDIA app runs in the user session |
| Python `ctypes` | Calling `NvCpl.dll` from outside the app to prove the API | [research/probes/](../research/probes/) |

## Step 1: UI layer: what does the toggle send?

The NVIDIA app is a CEF (embedded Chromium) shell. Its UI is an Angular app in `C:\Program Files\NVIDIA Corporation\NVIDIA app\www\`.

1. Find the visible label in `www\assets\i18n\en_US.json`: `"videoSuperResolution": "Super Resolution"` gives the key `system.video.videoSuperResolution`.
2. Find that key in the bundles. It's in `427.*.js` (the Video page and dialog) and `main.*.js` (the services):
   ```powershell
   python research/tools/ctx.py "www/427.<hash>.js" 900 3 "onApplyClick(){" "openVsrDialog(){"
   python research/tools/ctx.py "www/main.<hash>.js" 1200 2 "setVsrState(" "setVsrInfo(Z){" "setHdrInfo(Z){"
   ```
3. Read what it does:
   - The dialog calls `videoService.setVsrState()` on every change, throttled.
   - That sends bridge commands such as `SetSuperResolutionValue {superResolutionValue}`.
   - Apply sends `CommitState`.
4. List the command definitions by searching `main.*.js` for quoted names matching `SuperRes|Vsr|HDR`. Each is `{system:"CrimsonNative", module:"NvCplDisplayPlugin", method:"..."}`. The module name tells you which DLL to look at next.

## Step 2: native layer: which DLL, which API?

1. Find the module DLL: `Get-ChildItem "C:\Program Files\NVIDIA Corporation\NVIDIA app" -Recurse -Filter *DisplayPlugin*` gives `CEF\plugins\Base\NvCplDisplayPlugin.dll`. It embeds the JSON schema for every method, which confirms it's the handler.
2. Check its imports (REA `inspect_pe_imports`): no `nvapi64.dll`, but `LoadLibraryExW`/`GetProcAddress`, so it loads something at runtime.
3. Its strings give the answer: `loading nvcpl.dll failed` and a list of exports (`NvCplApiInit`, `NvCplApiSetSetting`, `NvCplApiGetSetting`, `NvCplApiExecute`, ...). Use [research/tools/dllrefs.py](../research/tools/dllrefs.py) with a pattern argument.
4. Find `nvcpl.dll`. There are **two copies**. Only the NVIDIA app's `NvCpl\nvcpl.dll` contains `NVCPLAPI_SETTING_VIDEO_SUPER_RESOLUTION_*` and `NVCPLAPI_SETTING_VIDEO_TRUE_HDR_INFO`. The System32 copy is older.
5. Deeper down, `nvcpl.dll` calls `nvapi_QueryInterface` (private NVAPI by numeric ID) through an internal "UXDriver Shim" layer. **This didn't need to be resolved.** Calling `NvCplApiSetSetting` is the right level, and the runtime hooks saw no NVAPI calls on the calling thread anyway.

The names give no numeric IDs. Those came from runtime observation.

## Step 3: runtime capture with Frida

1. Find the process that has the plugin loaded. It's the main `NVIDIA App.exe` process, not its CEF child processes:
   ```powershell
   Get-Process 'NVIDIA App' | % { $p=$_; try { if ($p.Modules | ? ModuleName -eq 'NvCplDisplayPlugin.dll') { $p.Id } } catch {} }
   ```
2. Attach [research/frida/settings_hook.js](../research/frida/settings_hook.js):
   ```powershell
   python research\frida\run_hook.py <pid> research\frida\settings_hook.js capture.jsonl 300
   ```
   - It hooks every `NvCplApi*` export.
   - Set/Execute/ManageState calls are logged in full: the four argument registers, two stack arguments, 96-byte dumps of the pointed-to memory before and after, and a backtrace.
   - Getters are logged once for each distinct (id, buffer) signature, so polling doesn't flood the log.
   - While a set call is in progress on a thread, it also logs `nvapi_QueryInterface` IDs, calls through the returned pointers, registry writes and `DeviceIoControl` on that thread.
3. **Flip the setting by hand in the NVIDIA app** and click Apply, for both On and Off, about 5 s apart. Change one slider as well, so the struct layout shows up. **Leave the NVIDIA app open** until the capture ends: closing it destroys the script (you'll see `NvCplApiClose` as the last records).
4. Decode the capture:
   ```powershell
   python research\tools\decode_capture.py capture.jsonl
   ```
   - For Get/SetSetting: `r8` = setting ID, stack argument 5 = size, `r9` = value buffer.
   - Compare On and Off: the dword that flips is the switch.
   - Dwords beyond `size` are unrelated stack bytes.
5. Catch Init. It runs at app startup, so attaching late misses it. Close the NVIDIA app, then launch it under Frida with [init_hook.js](../research/frida/init_hook.js), which hooks `NvCpl.dll` as soon as it loads:
   ```powershell
   python research\frida\spawn_hook.py "C:\Program Files\NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe" research\frida\init_hook.js init.jsonl 60
   ```
   Run it from a scratch directory: Chromium writes `debug.log` into the working directory.

Raw captures from the original session are in [research/captures/](../research/captures/).

## Step 4: prove it from outside the app

1. Run [research/probes/probe.py](../research/probes/probe.py). It's read-only: Init, read every known setting, then Close.
2. Run [research/probes/settest_vsr.py](../research/probes/settest_vsr.py). It sets VSR to 5, commits and reads back, then sets 0, commits and reads back. It leaves VSR Off.
3. Run with a normal `python`, **not `python -I`**: isolated mode hides the user site-packages (this caught Frida too).

## Re-deriving after an NVIDIA app update

1. Run `probe.py`. If every read returns rc=0 with sensible values (VSR `[1, value, …]`, HDR with brightness ≈ 400–1000), the IDs still hold. Test a toggle in the tray app, then add the new `NvCpl.dll` SHA-256 to `TestedNvCplHashes` (and the driver to `TestedDrivers`) in `CompatibilityCheck.cs`. Until then the app runs read-only and asks the user before allowing changes.
2. Otherwise check the setting names still exist in the new `NvCpl\nvcpl.dll`:
   ```powershell
   python research/tools/dllrefs.py "<path>\nvcpl.dll" "NVCPLAPI_SETTING_[A-Z_]*(HDR|VIDEO|VSR)"
   ```
3. Repeat step 3 (attach, toggle, decode) for both features, and update the constants in `NvCplApi.cs` and [NVCPL-API.md](NVCPL-API.md). If a layout changed, update `NvCplApi.SelfTest` too, then add the hash as in step 1.
4. If `NvCplApiSetSetting` no longer appears when you toggle, the plugin's route changed. Go back to steps 1–2 starting from the plugin's strings.

## Pitfalls hit along the way

- **Single-line minified bundles** make line-oriented `grep -o` with wide context extremely slow. Search by index instead.
- **Two `nvcpl.dll` copies:** use the NVIDIA app's.
- **Frida's `Unable to start idund` warning** is harmless.
- **Closing the NVIDIA app** while attached ends the capture. `run_hook.py` now handles that cleanly.
- **Decompilation wasn't available** (no Ghidra; Java 11 is too old for Ghidra 12). Runtime observation answered everything the tray app needs. Decompile `NvCplDisplayPlugin.dll` / `NvCpl.dll` only if you need the quality enum semantics or the meaning of the flag bits.

## Artifact identities (2026-11-29)

| File | SHA-256 |
| --- | --- |
| `CEF\plugins\Base\NvCplDisplayPlugin.dll` | `1ab74d6cff0c2a7e64afdb0f8602c6d3521041d768d935e3cef2ebab69787060` |
| `NvCpl\NvCpl.dll` | `a7703de492d47d4e75d6f77e7350a860b927f35be719b5e78a94e4d50d236da1` |
