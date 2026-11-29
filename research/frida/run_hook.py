"""Attach a Frida script to a running process and log its messages as JSON lines.

    python research/frida/run_hook.py <pid> research/frida/settings_hook.js capture.jsonl 240

Stops after <seconds>, or earlier if the target process exits.
"""
import json
import sys
import time

import frida

pid, script_path, log_path, secs = int(sys.argv[1]), sys.argv[2], sys.argv[3], int(sys.argv[4])
state = {"detached": False}
log = open(log_path, "w", encoding="utf-8")


def on_msg(m, data):
    rec = m.get("payload") if m["type"] == "send" else m
    log.write(json.dumps({"ts": round(time.time(), 3), **(rec if isinstance(rec, dict) else {"raw": rec})}) + "\n")
    log.flush()
    if m["type"] == "error" or (isinstance(rec, dict) and rec.get("t") in ("ready", "err", "info")):
        print(json.dumps(rec)[:300], flush=True)


def on_detached(reason, crash):
    state["detached"] = True
    print("DETACHED", reason, crash, flush=True)


sess = frida.attach(pid)
sess.on("detached", on_detached)
sc = sess.create_script(open(script_path, encoding="utf-8").read())
sc.on("message", on_msg)
sc.load()
print(f"ATTACHED pid={pid}; capturing for {secs}s -> {log_path}", flush=True)
end = time.time() + secs
try:
    while time.time() < end and not state["detached"]:
        time.sleep(0.5)
finally:
    if not state["detached"]:
        try:
            sc.unload()
            sess.detach()
        except frida.InvalidOperationError:
            pass  # target exited meanwhile
    log.close()
    print("FINISHED", flush=True)
