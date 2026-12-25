"""python draw.py signs.txt out.png [clip]   what the reader read, stroke by stroke: the points it took for the sign over the hand's way from a second before to a quarter second after."""
import sys
from PIL import Image, ImageDraw
P, R = {}, []
for line in open(sys.argv[1]):
    a = line.split()
    if a[0] == "P":
        P.setdefault((a[1], a[2]), []).append((float(a[3]), float(a[4]), float(a[5])))
    else:
        R.append((a[1], a[2], float(a[3]), a[4], [tuple(map(float, q.split(","))) for q in a[5:]]))
R = [r for r in R if len(sys.argv) < 4 or r[0] == sys.argv[3]]
W, S = 10, 150
im = Image.new("RGB", (W * S, (len(R) + W - 1) // W * S), "#FBF6EA")
d = ImageDraw.Draw(im)
for i, (f, k, t, sign, pts) in enumerate(R):
    x0, y0 = i % W * S, i // W * S
    way = [q[1:] for q in P[(f, k)] if t - 1.2 < q[0] < t + 0.3]
    a = pts + way
    cx, cy = (min(q[0] for q in a) + max(q[0] for q in a)) / 2, (min(q[1] for q in a) + max(q[1] for q in a)) / 2
    at = lambda q: (x0 + S / 2 + (q[0] - cx) * 85, y0 + S / 2 + 8 - (q[1] - cy) * 85)
    d.line([at(q) for q in way], fill="#C9BFAE", width=2)
    d.line([at(q) for q in pts], fill="#D9482B", width=3)
    d.text((x0 + 4, y0 + 3), f"{sign} {f[:1]}{k} {t:.1f}", fill="#222")
im.save(sys.argv[2])
