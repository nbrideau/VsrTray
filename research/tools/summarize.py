import json, sys, collections
recs = [json.loads(l) for l in open(sys.argv[1], encoding='utf-8') if l.strip()]
c = collections.Counter(r.get('t') for r in recs)
print('records', len(recs), dict(c))
q = collections.Counter(r['fn'] for r in recs if r.get('t') == 'enter-q')
print('distinct getter signatures:', dict(q))
t0 = recs[0]['ts'] if recs else 0
for r in recs:
    if r.get('t') in ('enter-q', 'leave-q', 'info', 'ready'):
        continue
    r = dict(r); r['ts'] = round(r['ts'] - t0, 2)
    s = json.dumps(r)
    print(s[:int(sys.argv[2]) if len(sys.argv) > 2 else 900])
