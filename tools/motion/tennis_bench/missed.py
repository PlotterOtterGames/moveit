"""Strikes in the recordings the detector didn't tell, with the hand's samples and what it told around them.  missed.py <dump dir> <recordings>"""
import sys, os, math
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'blade_bench'))
from truth import load
from score import label
d = sys.argv[1]; why = {}
for p in sys.argv[2:]:
    T, K = load(p); R, P = label(T, K); base = os.path.splitext(os.path.basename(p))[0]
    ev = [tuple(map(float, l.split(','))) for l in open(os.path.join(d, base + '.all.csv')) if l.strip()]
    sh = (K[:, 5, :2] + K[:, 6, :2]) / 2; torso = np.median(np.linalg.norm(sh - (K[:, 11, :2] + K[:, 12, :2]) / 2, axis=1))
    for r in R:
        if not r['kind'].startswith('strike'): continue
        if any(e[2] == r['side'] and r['a'] - .06 <= e[1] <= r['b'] + .08 and math.cos(math.radians(e[3] - r['way'])) > .3 for e in ev): continue
        w = 9 if r['side'] < 0 else 10; i0, i1 = np.searchsorted(T, [r['a'] - .13, r['b'] + .14])
        near = [e for e in ev if e[2] == r['side'] and r['a'] - .4 <= e[0] <= r['b'] + .4]
        prev = [e for e in near if e[0] <= r['b']]
        gap = r['a'] - prev[-1][1] if prev else 9
        k = 'a swing told %s before it' % ('< 0.1 s' if gap < .1 else '0.1-0.25 s' if gap < .25 else 'more than 0.25 s') if prev else 'nothing told'
        low = min(K[i0:i1, w, 3]); k += ', unsure samples' if low < .45 else ''
        why[k] = why.get(k, 0) + 1
        if len(sys.argv) < 40 and why[k] <= 4:
            rel = (K[i0:i1, w, :2] - sh[i0:i1]) / torso
            print(f"{base[5:19]} {r['a']-T[0]:.2f} {r['kind']} way {r['way']:.0f} far {r['far']:.2f} peak {r['peak']:.0f}: {k}; told " + ' '.join(f"{e[0]-r['a']:+.2f}s way {e[3]:.0f} v {e[4]:.1f}" for e in near))
            print('     ' + ' '.join(f"{(T[i]-r['a'])*1000:.0f}:({rel[i-i0,0]:.2f},{rel[i-i0,1]:.2f}|{K[i,w,3]:.2f})" for i in range(i0, i1)))
print(why)
