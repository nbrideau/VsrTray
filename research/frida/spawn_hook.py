import frida, json, sys, time
exe, script_path, log_path, secs = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4])
log = open(log_path, 'w', encoding='utf-8')
done = {'detached': False}
def on_msg(m, data):
    rec = m.get('payload') if m['type'] == 'send' else m
    log.write(json.dumps({'ts': round(time.time(), 3), **(rec if isinstance(rec, dict) else {'raw': rec})}) + '\n'); log.flush()
    if isinstance(rec, dict) and rec.get('t') in ('loaded', 'ready', 'info') or m['type'] == 'error':
        print(json.dumps(rec)[:300], flush=True)
pid = frida.spawn([exe])
sess = frida.attach(pid)
sess.on('detached', lambda reason, crash: (done.__setitem__('detached', True), print('DETACHED', reason, crash, flush=True)))
sc = sess.create_script(open(script_path, encoding='utf-8').read())
sc.on('message', on_msg)
sc.load()
frida.resume(pid)
print(f'SPAWNED pid={pid}; capturing for {secs}s -> {log_path}', flush=True)
end = time.time() + secs
while time.time() < end and not done['detached']:
    time.sleep(0.5)
if not done['detached']:
    try:
        sc.unload(); sess.detach()
    except frida.InvalidOperationError:
        pass
log.close()
print('FINISHED', flush=True)
