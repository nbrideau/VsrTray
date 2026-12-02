"""Causal test: does any write RtxVideoTray makes stop VSR from engaging?

CHANGES LIVE DISPLAY SETTINGS. Run only with the user's agreement, and only with --yes:
    python research/probes/write_test.py --yes

Before running:
  - Play a video of 720p or higher full screen in Edge (VSR needs 360p-1440p input) and leave it playing.
  - Close other GPU-heavy apps.
  - RtxVideoTray must not be running (it would fight over the settings).

What it does: turns VSR on (Auto) and waits until it engages (0x316 nonzero). Then it makes, one at a time,
every write RtxVideoTray can make, with the same bytes NvCplApi.cs sends (see docs/NVCPL-API.md): VSR off and
on, each quality 1-4, RTX HDR off/on, each HDR slider moved by one step, each status-indicator bit. After each
write it checks the readback and waits for VSR to engage again. At the end, and on any error or Ctrl+C, it
writes back the settings it started with. Each result is printed and saved to write_test_<time>.jsonl.
"""
import argparse
import ctypes
import json
import os
import sys
import time
from ctypes import c_int32, c_uint32, c_void_p, create_string_buffer

NVCPL_DIR = r"C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl"
VSR_INFO, VSR_STATUS, VSR_VALUE, HDR_INFO, HDR_STATUS, FLAGS = 0x315, 0x316, 0x317, 0x318, 0x319, 0x330
VSR_INDICATOR, HDR_INDICATOR = 0x100, 0x001
AUTO = 5
ENGAGE_TIMEOUT = 20.0   # seconds to wait for 0x316 to become nonzero
DROP_TIMEOUT = 10.0     # seconds to wait for 0x316 to return to 0 after VSR is turned off


class Api:
    def __init__(self):
        os.add_dll_directory(NVCPL_DIR)
        self.dll = ctypes.WinDLL(os.path.join(NVCPL_DIR, "NvCpl.dll"))
        d = self.dll
        d.NvCplApiInit.argtypes = [c_void_p] * 4
        d.NvCplApiGetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
        d.NvCplApiSetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
        d.NvCplApiExecute.argtypes = [c_uint32, c_uint32, c_uint32, c_uint32]
        d.NvCplApiClose.argtypes = [c_void_p]
        for f in (d.NvCplApiInit, d.NvCplApiGetSetting, d.NvCplApiSetSetting, d.NvCplApiExecute, d.NvCplApiClose):
            f.restype = c_int32
        rc = d.NvCplApiInit(None, None, create_string_buffer(64), None)
        if rc != 0:
            raise RuntimeError(f"NvCplApiInit rc={rc}")
        self.target = create_string_buffer(64)

    def read(self, sid, size):
        buf = create_string_buffer(64)
        rc = self.dll.NvCplApiGetSetting(1, self.target, sid, buf, size)
        if rc != 0:
            raise RuntimeError(f"read 0x{sid:x} rc={rc}")
        return [int.from_bytes(buf.raw[i:i + 4], "little", signed=True) for i in range(0, size, 4)]

    def write(self, sid, dwords):
        # Same as NvCplApi.Write + Commit: zeroed 64-byte buffer, the dwords, then Execute.
        raw = b"".join(int(v).to_bytes(4, "little", signed=True) for v in dwords)
        buf = create_string_buffer(raw + b"\0" * (64 - len(raw)))
        rc = self.dll.NvCplApiSetSetting(1, self.target, sid, buf, len(raw))
        if rc != 0:
            raise RuntimeError(f"write 0x{sid:x} rc={rc}")
        rc = self.dll.NvCplApiExecute(0x10000, 0, 0xFFFFFFFF, 0x181)
        if rc != 0:
            raise RuntimeError(f"Execute rc={rc}")

    # The writes RtxVideoTray makes, mirroring NvCplApi.cs.
    def set_vsr(self, value):
        self.write(VSR_VALUE, [value])

    def write_hdr(self, enabled, levels):
        nxt = [0] * 12
        nxt[1] = 1 if enabled else 0
        nxt[4:8] = levels
        self.write(HDR_INFO, nxt)

    def set_flag(self, bit, on):
        flags = self.read(FLAGS, 4)[0]
        nxt = flags | bit if on else flags & ~bit
        if nxt != flags:
            self.write(FLAGS, [nxt])

    def close(self):
        self.dll.NvCplApiClose(None)


def wait_for(api, want_engaged, timeout):
    """Polls 0x316 until it is nonzero (want_engaged) or zero. Returns (ok, last value, seconds)."""
    start = time.time()
    value = 0
    while time.time() - start < timeout:
        value = api.read(VSR_STATUS, 4)[0]
        if (value != 0) == want_engaged:
            return True, value, round(time.time() - start, 1)
        time.sleep(0.5)
    return False, value, round(time.time() - start, 1)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--yes", action="store_true", help="confirm that this may change live display settings")
    args = parser.parse_args()
    if not args.yes:
        print(__doc__)
        print("Not run: add --yes to confirm.")
        return 2

    api = Api()
    original = {
        "vsr": api.read(VSR_VALUE, 4)[0],
        "hdr": api.read(HDR_INFO, 48),
        "flags": api.read(FLAGS, 4)[0],
    }
    hdr_supported = original["hdr"][0] == 1
    log_path = f"write_test_{time.strftime('%Y%m%d_%H%M%S')}.jsonl"
    results = []

    def record(step, ok, detail):
        entry = {"step": step, "ok": ok, **detail}
        results.append(entry)
        print(f"{'PASS' if ok else 'FAIL'}  {step:38} {json.dumps(detail)}", flush=True)
        with open(log_path, "a", encoding="utf-8") as f:
            f.write(json.dumps(entry) + "\n")

    def check_engaged(step, extra=None):
        ok, value, secs = wait_for(api, True, ENGAGE_TIMEOUT)
        record(step, ok, {"vsr_status": value, "seconds": secs, **(extra or {})})
        return ok

    print(f"Original: VSR {original['vsr']}, HDR {original['hdr']}, flags 0x{original['flags']:x}")
    try:
        # Baseline: VSR on Auto must engage before any test means anything.
        api.set_vsr(AUTO)
        if not check_engaged("baseline: VSR Auto engages"):
            print("VSR did not engage at baseline. Is a 720p+ video playing full screen? Stopping.")
            return 1

        # VSR off, then on again.
        api.set_vsr(0)
        ok, value, secs = wait_for(api, False, DROP_TIMEOUT)
        record("VSR off: status drops to 0", ok, {"vsr_status": value, "seconds": secs,
                                                  "readback": api.read(VSR_VALUE, 4)[0]})
        api.set_vsr(AUTO)
        check_engaged("VSR on (Auto) again")

        # Each quality level: readback, engagement, and what 0x316 reports (is it the level in use?).
        for q in (1, 2, 3, 4):
            api.set_vsr(q)
            readback = api.read(VSR_VALUE, 4)[0]
            check_engaged(f"VSR quality {q}", {"readback": readback, "readback_ok": readback == q})
        api.set_vsr(AUTO)
        check_engaged("VSR back to Auto")

        if hdr_supported:
            levels = original["hdr"][4:8]
            enabled = original["hdr"][1] == 1
            # HDR toggle, keeping the sliders (SetHdr).
            for state in (not enabled, enabled):
                api.write_hdr(state, levels)
                hdr = api.read(HDR_INFO, 48)
                check_engaged(f"RTX HDR {'on' if state else 'off'}",
                              {"hdr_enabled": hdr[1], "sliders_kept": hdr[4:8] == levels})
            # Each slider moved one step and back (SetHdrLevels).
            peak_max, peak_min = original["hdr"][8], original["hdr"][9]
            for index, name, lo, hi in ((4, "peak brightness", peak_min, peak_max), (5, "middle grey", 10, 100),
                                        (6, "contrast", 0, 200), (7, "saturation", 0, 200)):
                if index == 4 and peak_max <= peak_min:
                    record(f"HDR {name}: skipped", True, {"reason": "no range reported"})
                    continue
                moved = list(levels)
                moved[index - 4] = levels[index - 4] - 1 if levels[index - 4] > lo else levels[index - 4] + 1
                api.write_hdr(enabled, moved)
                readback = api.read(HDR_INFO, 48)[4:8]
                check_engaged(f"HDR {name} {levels[index - 4]} -> {moved[index - 4]}",
                              {"readback_ok": readback == moved})
                api.write_hdr(enabled, levels)
        else:
            record("RTX HDR: skipped", True, {"reason": "0x318 reports RTX HDR not supported"})

        # Each status-indicator bit off and on (SetVsrIndicator / SetHdrIndicator).
        for bit, name in ((VSR_INDICATOR, "VSR indicator"), (HDR_INDICATOR, "HDR indicator")):
            was_on = bool(original["flags"] & bit)
            for on in (not was_on, was_on):
                before = api.read(FLAGS, 4)[0]
                api.set_flag(bit, on)
                after = api.read(FLAGS, 4)[0]
                check_engaged(f"{name} {'on' if on else 'off'}",
                              {"flags": f"0x{before:x} -> 0x{after:x}", "only_that_bit": (before ^ after) & ~bit == 0})
    except KeyboardInterrupt:
        print("Interrupted.")
    finally:
        # Put back exactly what was there: VSR value, HDR enabled + sliders, the flags.
        try:
            api.set_vsr(original["vsr"])
            if hdr_supported:
                api.write_hdr(original["hdr"][1] == 1, original["hdr"][4:8])
            api.write(FLAGS, [original["flags"]])
            restored = (api.read(VSR_VALUE, 4)[0] == original["vsr"]
                        and api.read(HDR_INFO, 48)[1] == original["hdr"][1]
                        and api.read(HDR_INFO, 48)[4:8] == original["hdr"][4:8]
                        and api.read(FLAGS, 4)[0] == original["flags"])
            print(f"Original settings restored: {'yes' if restored else 'NO, check the NVIDIA app'}")
        finally:
            api.close()

    failed = [r for r in results if not r["ok"]]
    print(f"\n{len(results) - len(failed)} passed, {len(failed)} failed. Log: {log_path}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
