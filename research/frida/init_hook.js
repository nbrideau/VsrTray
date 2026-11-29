'use strict';
// Records NvCpl.dll start-up: NvCplApiInit and the first call of every other NvCplApi export.
const seen = {};
function hex(p, n) {
  try {
    if (p.isNull() || p.compare(ptr(0x10000)) < 0) return null;
    return Array.from(new Uint8Array(p.readByteArray(n))).map(x => x.toString(16).padStart(2, '0')).join('');
  } catch (e) { return null; }
}
function strs(p) {
  const o = {};
  try { const a = p.readCString(); if (a && /^[ -~]{2,}$/.test(a)) o.ansi = a; } catch (e) {}
  try { const w = p.readUtf16String(); if (w && /^[ -~]{2,}$/.test(w)) o.wide = w; } catch (e) {}
  return o;
}
function snap(ctx) {
  const r = {}, sp = ctx.rsp;
  for (const k of ['rcx', 'rdx', 'r8', 'r9']) {
    const v = ctx[k];
    r[k] = { v: v.toString(), mem: hex(v, 128), s: strs(v) };
  }
  for (let i = 5; i <= 8; i++) r['stk' + i] = hex(sp.add(0x8 * (i)), 8);
  return r;
}
function hookNvCpl(m) {
  send({ t: 'loaded', base: m.base.toString(), path: m.path });
  for (const e of m.enumerateExports()) {
    if (e.type !== 'function' || !e.name.startsWith('NvCpl')) continue;
    const name = e.name;
    Interceptor.attach(e.address, {
      onEnter() {
        seen[name] = (seen[name] || 0) + 1;
        this.log = name === 'NvCplApiInit' || seen[name] <= 2;
        if (!this.log) return;
        this.c = { rcx: this.context.rcx, rdx: this.context.rdx, r8: this.context.r8, r9: this.context.r9 };
        send({ t: 'enter', fn: name, n: seen[name], tid: Process.getCurrentThreadId(), args: snap(this.context),
               bt: Thread.backtrace(this.context, Backtracer.ACCURATE).slice(0, 4).map(a => DebugSymbol.fromAddress(a).toString()) });
      },
      onLeave(rv) {
        if (!this.log) return;
        const after = {};
        for (const k in this.c) { const h = hex(this.c[k], 128); if (h) after[k] = h; }
        send({ t: 'leave', fn: name, n: seen[name], ret: rv.toString(), after });
      }
    });
  }
  send({ t: 'ready' });
}
const already = Process.findModuleByName('NvCpl.dll');
if (already) hookNvCpl(already);
else {
  const obs = Process.attachModuleObserver({
    onAdded(m) { if (m.name.toLowerCase() === 'nvcpl.dll') hookNvCpl(m); }
  });
}
send({ t: 'info', msg: 'observer armed' });
