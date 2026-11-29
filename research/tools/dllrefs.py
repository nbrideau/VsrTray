import re, sys
d = open(sys.argv[1], 'rb').read()
pat = re.compile(sys.argv[2] if len(sys.argv) > 2 else r'(?i)\.dll\b|nvcpl|nvapi|\\NVIDIA|Software\\|SYSTEM\\')
seen = set()
for m in re.finditer(rb'[ -~]{4,}', d):
    s = m.group().decode()
    if pat.search(s) and len(s) < 220 and s not in seen:
        seen.add(s); print("A %08x %s" % (m.start(), s))
for m in re.finditer(rb'(?:[ -~]\x00){4,}', d):
    s = m.group().decode('utf-16le')
    if pat.search(s) and s not in seen:
        seen.add(s); print("W %08x %s" % (m.start(), s))
