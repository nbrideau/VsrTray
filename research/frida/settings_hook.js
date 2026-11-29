'use strict';
// Observes how NvCpl.dll applies RTX Video Super Resolution. Read-only: logs, never modifies args.
const scope = {};               // threadId -> depth of "interesting" NvCplApi call
const getSeen = {};             // dedupe noisy getters
const hookedNvapi = {};         // fnptr -> id
function out(o) { send(o); }

function dump(p, n) {
  try {
    if (p.isNull() || p.compare(ptr(0x10000)) < 0) return null;
    const b = p.readByteArray(n);
    return Array.from(new Uint8Array(b)).map(x => x.toString(16).padStart(2, '0')).join('');
  } catch (e) { return null; }
}
function regs(ctx, args) {
  const r = { rcx: ctx.rcx.toString(), rdx: ctx.rdx.toString(), r8: ctx.r8.toString(), r9: ctx.r9.toString() };
  const sp = ctx.rsp;
  r.stk5 = dump(sp.add(0x28), 8); r.stk6 = dump(sp.add(0x30), 8);
  return r;
}
function dumps(ctx) {
  const d = {};
  for (const k of ['rcx', 'rdx', 'r8', 'r9']) { const v = dump(ctx[k], 96); if (v) d[k] = v; }
  return d;
}
function inScope() { return (scope[Process.getCurrentThreadId()] || 0) > 0; }

const nvcpl = Process.findModuleByName('NvCpl.dll');
if (!nvcpl) { out({ t: 'err', msg: 'NvCpl.dll not loaded' }); }
const loud = /SetSetting|Execute|ManageState|BlockDisplayChange/;
for (const e of nvcpl.enumerateExports()) {
  if (e.type !== 'function' || !e.name.startsWith('NvCplApi')) continue;
  const name = e.name;
  Interceptor.attach(e.address, {
    onEnter(args) {
      this.isLoud = loud.test(name);
      this.ctx0 = { rcx: this.context.rcx, rdx: this.context.rdx, r8: this.context.r8, r9: this.context.r9 };
      if (this.isLoud) {
        const tid = Process.getCurrentThreadId();
        scope[tid] = (scope[tid] || 0) + 1;
        out({ t: 'enter', fn: name, tid, regs: regs(this.context), mem: dumps(this.context),
              bt: Thread.backtrace(this.context, Backtracer.ACCURATE).slice(0, 6).map(a => DebugSymbol.fromAddress(a).toString()) });
      } else {
        const key = name + ':' + this.context.rcx + ':' + this.context.rdx;
        getSeen[key] = (getSeen[key] || 0) + 1;
        this.first = getSeen[key] === 1;
        if (this.first) out({ t: 'enter-q', fn: name, regs: regs(this.context), mem: dumps(this.context) });
      }
    },
    onLeave(rv) {
      if (this.isLoud) {
        const tid = Process.getCurrentThreadId();
        const m = {};
        for (const k of ['rcx', 'rdx', 'r8', 'r9']) { const v = dump(this.ctx0[k], 96); if (v) m[k] = v; }
        out({ t: 'leave', fn: name, tid, ret: rv.toString(), memAfter: m });
        scope[tid]--;
      } else if (this.first) {
        const m = {};
        for (const k of ['rcx', 'rdx', 'r8', 'r9']) { const v = dump(this.ctx0[k], 96); if (v) m[k] = v; }
        out({ t: 'leave-q', fn: name, ret: rv.toString(), memAfter: m });
      }
    }
  });
}

// nvapi_QueryInterface: log IDs in scope, and hook the returned function so later calls are seen too.
const nvapi = Process.findModuleByName('nvapi64.dll');
if (nvapi) {
  const qi = nvapi.findExportByName('nvapi_QueryInterface');
  Interceptor.attach(qi, {
    onEnter(args) { this.id = args[0].toUInt32(); },
    onLeave(rv) {
      const id = '0x' + this.id.toString(16).padStart(8, '0');
      if (inScope()) out({ t: 'qi', id, fn: rv.toString() });
      const k = rv.toString();
      if (!rv.isNull() && !(k in hookedNvapi)) {
        hookedNvapi[k] = id;
        try {
          Interceptor.attach(rv, {
            onEnter() {
              if (!inScope()) return;
              this.on = true; this.c0 = { rcx: this.context.rcx, rdx: this.context.rdx, r8: this.context.r8, r9: this.context.r9 };
              out({ t: 'nvapi-call', id, regs: regs(this.context), mem: dumps(this.context) });
            },
            onLeave(r) {
              if (!this.on) return;
              const m = {};
              for (const kk of ['rcx', 'rdx', 'r8', 'r9']) { const v = dump(this.c0[kk], 96); if (v) m[kk] = v; }
              out({ t: 'nvapi-ret', id, ret: r.toString(), memAfter: m });
            }
          });
        } catch (e) { out({ t: 'err', msg: 'hook ' + id + ': ' + e }); }
      }
    }
  });
  out({ t: 'info', msg: 'nvapi64 hooked at ' + nvapi.base });
} else out({ t: 'info', msg: 'nvapi64.dll not loaded in this process' });

// Side effects in scope: registry writes and DeviceIoControl.
function hookExp(mod, name, fmt) {
  const m = Process.findModuleByName(mod); if (!m) return;
  const a = m.findExportByName(name); if (!a) return;
  Interceptor.attach(a, { onEnter(args) { if (inScope()) out(Object.assign({ t: 'api', fn: mod + '!' + name }, fmt(args))); } });
}
const s = (p, w) => { try { return p.isNull() ? null : (w ? p.readUtf16String() : p.readCString()); } catch (e) { return null; } };
hookExp('kernelbase.dll', 'RegSetValueExW', a => ({ value: s(a[1], true), type: a[3].toInt32(), data: dump(a[4], Math.min(a[5].toInt32(), 64)) }));
hookExp('kernelbase.dll', 'RegSetValueExA', a => ({ value: s(a[1], false), type: a[3].toInt32(), data: dump(a[4], Math.min(a[5].toInt32(), 64)) }));
hookExp('kernelbase.dll', 'RegCreateKeyExW', a => ({ key: s(a[1], true) }));
hookExp('kernelbase.dll', 'RegOpenKeyExW', a => ({ key: s(a[1], true) }));
hookExp('kernelbase.dll', 'DeviceIoControl', a => ({ ioctl: '0x' + (a[1].toUInt32() >>> 0).toString(16), inLen: a[3].toInt32(), inBuf: dump(a[2], Math.min(a[3].toInt32(), 96)) }));
hookExp('rpcrt4.dll', 'NdrClientCall3', a => ({ proc: a[1].toInt32() }));
hookExp('rpcrt4.dll', 'NdrClientCall2', a => ({}));

out({ t: 'ready', nvcpl: nvcpl.base.toString(), nvcplPath: nvcpl.path });
