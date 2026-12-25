"""Tenis!'s swing detector on recordings of real arms (bench.sh real): the arms' own quick moves, labelled from the wrist's path smoothed both ways
in time (blade_bench/score.py), beside the swings the detector told: found or not, how long after the hand's fastest moment, at one player's rate
of poses and at two players' (2 of 3 with the focus, 1 of 2 without).  score.py <dump dir> <recordings>"""
import sys, os, math
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'blade_bench'))
from truth import load  # noqa: E402
from score import label  # noqa: E402

LIST = '--list' in sys.argv
d, paths = [a for a in sys.argv[1:] if a != '--list'][0], [a for a in sys.argv[1:] if a != '--list'][1:]
labels = [(p, *label(*load(p))[:1]) for p in paths]
# the way a move goes for a racket in that hand: across the body (a forehand) or outward (a backhand: left to right for a right hand), up, down
def way(r):
    w = math.radians(r['way']); x, y = math.cos(w) * r['side'], math.sin(w)
    return 'across (forehand)' if x < -0.64 else 'outward (backhand)' if x > 0.64 else 'up' if y > 0 else 'down'
for rate in ('all', '2of3', '1of2'):
    rows = {k: [0, 0, []] for k in ('strike, across (forehand)', 'strike, outward (backhand)', 'strike, up', 'strike, down', 'coming home', 'drawing back', 'slow')}
    told = stray = 0; back = [0, 0]
    for p, R in labels:
        ev = [tuple(map(float, l.split(','))) for l in open(os.path.join(d, os.path.splitext(os.path.basename(p))[0] + f'.{rate}.csv')) if l.strip()]
        told += len(ev); used = set()
        for r in R:
            kind = r['kind']
            if kind.startswith('fast'): continue
            if kind.startswith('strike'): kind = 'strike, ' + way(r)
            m = [e for e in ev if e[2] == r['side'] and r['a'] - 0.06 <= e[1] <= r['b'] + 0.08 and math.cos(math.radians(e[3] - r['way'])) > 0.3]
            rows[kind][0] += 1
            if LIST and rate == 'all' and kind.startswith('strike') and not m: print(f"MISSED {os.path.basename(p)[:19]} {r['a']:.3f} {r['b']:.3f} side {r['side']} {kind} far {r['far']:.2f} peak {r['peak']:.1f} vis {r['vis']:.2f}")
            if m:
                rows[kind][1] += 1; rows[kind][2].append(m[0][0] - r['pk']); used.update(m)
        stray += len([e for e in ev if e not in used and not e[5]])
    print(f"-- {dict(all='one player (31 poses a second)', **{'2of3': 'two players, the ball coming (21)', '1of2': 'two players, even turns (15)'})[rate]}: {told} swings told, {stray} strong ones of no such move")
    for k, (n, h, lag) in rows.items():
        if n: print(f"  {k:28}{h:4} of {n:4} ({100 * h / n:3.0f} %)" + (f"   told after its fastest moment (ms) {' / '.join(str(int(1000 * x)) for x in np.percentile(lag, [10, 50, 90]))}" if lag else ''))
