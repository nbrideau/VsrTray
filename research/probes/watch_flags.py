"""Read-only watcher: prints the known 4-byte RTX Video settings whenever one changes.

Use it to find which bit of 0x330 a checkbox in the NVIDIA app controls: start it,
then tick and untick the checkbox in the NVIDIA app. Changes nothing.
    python research/probes/watch_flags.py
"""
import ctypes
import os
import sys
import time
from ctypes import c_int32, c_uint32, c_void_p, create_string_buffer

NVCPL_DIR = r"C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl"
IDS = {0x316: "VSR status", 0x317: "VSR value", 0x319: "HDR status", 0x324: "unknown", 0x32F: "VSR GPU util", 0x330: "VSR/HDR flags"}


def main() -> int:
    os.add_dll_directory(NVCPL_DIR)
    dll = ctypes.WinDLL(os.path.join(NVCPL_DIR, "NvCpl.dll"))
    dll.NvCplApiInit.argtypes = [c_void_p] * 4
    dll.NvCplApiGetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
    dll.NvCplApiClose.argtypes = [c_void_p]
    for f in (dll.NvCplApiInit, dll.NvCplApiGetSetting, dll.NvCplApiClose):
        f.restype = c_int32

    if (rc := dll.NvCplApiInit(None, None, create_string_buffer(64), None)) != 0:
        print(f"Init failed rc={rc}", flush=True)
        return 1

    target = create_string_buffer(64)
    last: dict[int, int | None] = {}
    try:
        while True:
            for sid, name in IDS.items():
                buf = create_string_buffer(64)
                rc = dll.NvCplApiGetSetting(1, target, sid, buf, 4)
                value = int.from_bytes(buf.raw[:4], "little") if rc == 0 else None
                if sid not in last or last[sid] != value:
                    shown = f"0x{value:08x} ({value:032b})" if value is not None else f"rc={rc}"
                    print(f"{time.strftime('%H:%M:%S')} 0x{sid:03x} {name:14} {shown}", flush=True)
                    last[sid] = value
            time.sleep(0.5)
    except KeyboardInterrupt:
        pass
    finally:
        dll.NvCplApiClose(None)
    return 0


if __name__ == "__main__":
    sys.exit(main())
