import sys
# usage: ctx.py <file> <width> <maxhits> term [term...]
path, width, maxhits = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
data = open(path, encoding="utf-8", errors="replace").read()
for term in sys.argv[4:]:
    i, n = 0, 0
    while n < maxhits:
        i = data.find(term, i)
        if i < 0:
            break
        print(f"--- {term} @ {i}")
        print(data[max(0, i - width):i + len(term) + width])
        i += len(term)
        n += 1
