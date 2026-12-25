"""How the detector's way and speed of a strike compare with the arm's own (the wrist's path smoothed both ways in time): sideways strikes told as
straight down or up, how far the way is off, the told speed against the hand's fastest.  ways.py <dump dir> <recordings>"""
import sys, os, math
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'blade_bench'))
from truth import load
from score import label
d = sys.argv[1]
L = [(p, label(*load(p))[0]) for p in sys.argv[2:]]
for rate in ('all', '2of3', '1of2'):
    n = down = up = 0; off = []; ratio = []; when = []
    for p, R in L:
        ev = [tuple(map(float, l.split(','))) for l in open(os.path.join(d, os.path.splitext(os.path.basename(p))[0] + f'.{rate}.csv')) if l.strip()]
        for r in R:
            if not r['kind'].startswith('strike'): continue
            m = [e for e in ev if e[2] == r['side'] and r['a'] - .06 <= e[1] <= r['b'] + .08 and math.cos(math.radians(e[3] - r['way'])) > 0]
            if not m: continue
            e = m[0]; off.append(abs((e[3] - r['way'] + 180) % 360 - 180)); ratio.append(e[4] / r['peak']); when.append(e[1] - r['pk'])
            if abs(math.sin(math.radians(r['way']))) < 0.64:
                n += 1; s = math.sin(math.radians(e[3])); down += s <= -.77; up += s >= .77
    q = lambda v, m=1: ' / '.join(f'{m*x:.2f}' if m == 1 else f'{m*x:.0f}' for x in np.percentile(v, [10, 50, 90]))
    print(f"  {rate:5} {n} sideways strikes: {down} told as down, {up} as up; way off (degrees) {q(off, 1.0001)}; speed told / fastest {q(ratio)}; its moment against the fastest (ms) {q(when, 1000)}")
