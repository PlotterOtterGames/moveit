"""Strong swings the detector told that the hand never made: the box's own pose run of a clip against the heavy teacher's on the same frames.
A swing is real when the teacher's wrist went the same way, at least 40 % as far, within the same moment.  false.py <dump dir> <run.jsonl> <teacher.jsonl>"""
import sys, os, math
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'blade_bench'))
from truth import load
d, run, teacher = sys.argv[1:4]
T, K = load(teacher); T0, _ = load(run); base = os.path.splitext(os.path.basename(run))[0]
T = T - T[0] + T0[0] if abs(T[0] - T0[0]) > 5 else T
sh = (K[:, 5, :2] + K[:, 6, :2]) / 2; torso = np.median(np.linalg.norm(sh - (K[:, 11, :2] + K[:, 12, :2]) / 2, axis=1))
P = {-1: (K[:, 9, :2] - sh) / torso, 1: (K[:, 10, :2] - sh) / torso}
for rate in ('all', '2of3', '1of2'):
    ev = [tuple(map(float, l.split(','))) for l in open(os.path.join(d, f'{base}.{rate}.csv')) if l.strip()]
    bad = []; real = {0: 0, 1: 0}; false = {0: 0, 1: 0}
    for told, t, side, way, speed, gentle in ev:
        w = np.array([math.cos(math.radians(way)), math.sin(math.radians(way))]); i = np.where((T > t - .2) & (T < t + .2))[0]
        a = P[int(side)][i] @ w; far = max((a[j:].max() - a[j] for j in range(len(a))), default=0)
        ok = far >= max(0.15, 0.4 * min(speed, 6) * 0.1); (real if ok else false)[int(gentle)] += 1
        if not ok and not gentle: bad.append(f"{t-T0[0]:.2f}s side {side:.0f} way {way:.0f} speed {speed:.1f} teacher moved {far:.2f} told +{(told-t)*1000:.0f}")
    if "--list" in sys.argv and rate == "all": [print("     ", x) for x in bad]
    print(f"  {rate:5} strong {real[0]} real, {false[0]} false; gentle {real[1]} real, {false[1]} false  ({(T[-1]-T[0])/60:.1f} min)")
