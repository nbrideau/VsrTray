"""Test plan 9.1: does NvCplApiSetSetting only stage a value until NvCplApiExecute commits it?

CHANGES LIVE SETTINGS: turns VSR on (Auto, 0x317 = 5) and back off. Ask the user before running.
Needs VSR off (0x317 = 0) to start; it aborts otherwise. Run watch_flags.py in another process at the
same time: it reads through its own NvCpl session, so it shows when the change reaches the driver,
while the reads here show what this session sees.

Steps (timestamps line up with the watcher's):
  1. Read 0x317 and 0x315[1] (expected 0).
  2. SetSetting 0x317 = 5, no Execute. Read now and again after 6 s (the watcher polls every 0.5 s).
  3. Execute. Read now and again after 6 s.
  4. Restore: SetSetting 0x317 = 0 and Execute (also done if any step fails), read back.
    python research/probes/stage_test.py
"""
import ctypes
import os
import sys
import time
from ctypes import c_int32, c_uint32, c_void_p, create_string_buffer

NVCPL_DIR = r"C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl"
VSR_INFO, VSR_VALUE, AUTO = 0x315, 0x317, 5

os.add_dll_directory(NVCPL_DIR)
dll = ctypes.WinDLL(os.path.join(NVCPL_DIR, "NvCpl.dll"))
dll.NvCplApiInit.argtypes = [c_void_p] * 4
dll.NvCplApiGetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
dll.NvCplApiSetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
dll.NvCplApiExecute.argtypes = [c_uint32, c_uint32, c_uint32, c_uint32]
dll.NvCplApiClose.argtypes = [c_void_p]
for f in (dll.NvCplApiInit, dll.NvCplApiGetSetting, dll.NvCplApiSetSetting, dll.NvCplApiExecute, dll.NvCplApiClose):
    f.restype = c_int32

target = create_string_buffer(64)   # all zero: the global target, as the NVIDIA app uses


def log(msg: str) -> None:
    print(f"{time.strftime('%H:%M:%S')} {msg}", flush=True)


def read(label: str) -> int:
    info, val = create_string_buffer(64), create_string_buffer(64)
    r1 = dll.NvCplApiGetSetting(1, target, VSR_INFO, info, 20)
    r2 = dll.NvCplApiGetSetting(1, target, VSR_VALUE, val, 4)
    value = int.from_bytes(val.raw[:4], "little")
    current = int.from_bytes(info.raw[4:8], "little")
    log(f"{label:<28} 0x317 = {value}  0x315[1] = {current}  (rc {r1}/{r2})")
    return value


def set_value(v: int) -> None:
    rc = dll.NvCplApiSetSetting(1, target, VSR_VALUE, create_string_buffer(v.to_bytes(4, "little") + b"\0" * 60), 4)
    log(f"SetSetting 0x317 = {v} rc={rc}")


def execute() -> None:
    log(f"Execute rc={dll.NvCplApiExecute(0x10000, 0, 0xFFFFFFFF, 0x181)}")


def main() -> int:
    if (rc := dll.NvCplApiInit(None, None, create_string_buffer(64), None)) != 0:
        log(f"Init failed rc={rc}")
        return 1
    try:
        if read("1. start") != 0:
            log("VSR is not off (0x317 != 0): turn it off first. Nothing changed.")
            return 1
        try:
            set_value(AUTO)
            read("2. after Set, no Execute")
            time.sleep(6)
            read("2. 6 s later, no Execute")
            execute()
            read("3. after Execute")
            time.sleep(6)
            read("3. 6 s after Execute")
        finally:
            set_value(0)
            execute()
            time.sleep(1.5)
            read("4. restored")
        return 0
    finally:
        log(f"Close rc={dll.NvCplApiClose(None)}")


if __name__ == "__main__":
    sys.exit(main())
