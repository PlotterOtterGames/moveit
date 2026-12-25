"""Where every tree, bush, flower, lamp and person of the fair stands (plain numpy, always the same): a list of (kind, x, y, z, turn, size, tone)."""
import math
import random

import numpy as np

TAU_ = 2 * math.pi

import world_plan as W
from track import Track


def scene(track=None):
    track = track or Track()
    rnd = random.Random(4)
    g = lambda x, y: float(W.land(x, y))
    far = lambda x, y: float(W.path_far(x, y))
    P = track.P[::5]
    out = []
    taken = [(W.WHEEL[0], W.WHEEL[1], 10.5), (*W.CAROUSEL, 8.0)] + [(x, y, 3.6 * s + 2.2 + (2.2 if n == "TentBig" else 0)) for n, x, y, s, _ in W.TENTS] + [(x, y, 2.0) for x, y, _ in W.CARTS] + [(50, 6, 8.0), (44, 2, 7), (56, 9, 7)]
    tent = [track.at(s)[0][:2] for s in np.arange(202, 240, 4)]

    def clear(x, y, r, tall):
        """Nothing grows into the ride, nor into where the camera flies behind it."""
        d = np.hypot(P[:, 0] - x, P[:, 1] - y)
        z = g(x, y)
        near = d < r + 1.9
        if (near & (P[:, 2] < z + tall + 1.2)).any():
            return False
        if any(math.hypot(x - a, y - b) < q + r * 0.6 for a, b, q in taken):
            return False
        return not any(math.hypot(x - a, y - b) < 7.0 + r * 0.5 for a, b in tent)

    def put(kind, x, y, size, sink=0.12, tone=1.0, turn=None):
        out.append((kind, x, y, g(x, y) - sink, rnd.uniform(0, 360) if turn is None else turn, size, tone))
    trees = []
    # trees: thick on the hills at the sides and behind, single ones between the tents
    for i in range(5200):
        x, y = rnd.uniform(-150, 150), rnd.uniform(-120, 100)
        h = g(x, y)
        if h < 1.5 or far(x, y) < 3.2:
            continue
        inner = abs(x) < 42 and 14 < y < 100
        want = 0.10 if inner else 0.75 if abs(x) < 84 and y > -36 else 0.5
        if -14 < x < 8 and 4 < y < 34:       # (the drop's own view stays open)
            continue
        if rnd.random() > want:
            continue
        s = rnd.uniform(0.80, 1.35) * (1.0 if inner else 1.12)
        apart = 3.5 if inner else 3.9 if abs(x) < 84 and y > -36 else 5.6
        if any(abs(x - a) < apart and math.hypot(x - a, y - b) < apart for a, b in trees[-1500:]) or not clear(x, y, 2.3 * s, 6.4 * s):
            continue
        trees.append((x, y))
        if y > 82 and h < 3.2 or inner and rnd.random() < 0.18:
            put(rnd.choice(("Palm", "PalmTall")), x, y, s * 1.02)
        else:
            put("TreeRound", x, y, s, 0.15, rnd.uniform(0.93, 1.05))
    # bushes and flower beds along the paths and at the ride's feet
    n = 0
    for i in range(2600):
        x, y = rnd.uniform(-64, 74), rnd.uniform(-26, 94)
        d = far(x, y)
        ride = float(np.hypot(P[:, 0] - x, P[:, 1] - y).min())
        if g(x, y) < 1.4 or d < 2.6 or not (d < 6.5 or 2.2 < ride < 7.5 and rnd.random() < 0.6) or rnd.random() > 0.42:
            continue
        kind = rnd.choice(("BushFlower", "Bush", "FlowerBed", "Bush", "BushFlower", "FlowerBedSun"))
        s = rnd.uniform(1.0, 1.55)
        if not clear(x, y, 0.8 * s, 1.0 * s) or any(math.hypot(x - a, y - b) < 2.4 for a, b in trees) or any(q[0] in ("BushFlower", "Bush", "FlowerBed", "FlowerBedSun") and math.hypot(x - q[1], y - q[2]) < 2.6 for q in out[-260:]):
            continue
        put(kind, x, y, s, 0.08)
        n += 1
    # tufts and little flowers where the ride comes near the ground
    for i in range(5000):
        x, y = rnd.uniform(-60, 72), rnd.uniform(-28, 92)
        k = int(np.argmin(np.hypot(P[:, 0] - x, P[:, 1] - y)))
        ride, over = float(math.hypot(P[k, 0] - x, P[k, 1] - y)), float(P[k, 2]) - g(x, y)
        if g(x, y) < 1.6 or ride > 11 or over > 9 or far(x, y) < 1.9 or rnd.random() > 0.55 or 0.5 + 0.5 * float(W.cloudy(x * 0.32, y * 0.32, 5)) < rnd.uniform(0.2, 0.9):
            continue
        if any(math.hypot(x - a, y - b) < q for a, b, q in taken):
            continue
        put(rnd.choice(("Tuft", "Tuft", "GrassTall", "FlowersA", "FlowersB")), x, y, rnd.uniform(0.8, 1.3), 0.03)
    # lamps along the paths
    for p in W.PATHS:
        side = 1
        for (a, b), (c, e) in zip(p, p[1:]):
            m = math.hypot(c - a, e - b)
            for k in range(int(m / 7.5)):
                t = (k + 0.5) * 7.5 / m
                x, y = a + (c - a) * t - (e - b) / m * 2.2 * side, b + (e - b) * t + (c - a) / m * 2.2 * side
                side = -side
                if g(x, y) > 1.3 and clear(x, y, 0.3, 3.6) and far(x, y) > 1.7:
                    put("Lamp", x, y, 1.0, 0.0, turn=0)
    # people on their way
    k = 0
    for i in range(2400):
        x, y = rnd.uniform(-46, 46), rnd.uniform(34, 96)
        if far(x, y) < 1.35 and k < 74 and not any(q[0].startswith("Folk") and math.hypot(q[1] - x, q[2] - y) < 1.1 for q in out[-80:]) and clear(x, y, 0.3, 1.8):
            put(f"Folk{k % 9}", x, y, 1.22, 0.0)
            k += 1
    for x, y, t in W.CARTS:
        put("Cart", x, y, 1.0, 0.02, turn=t)
    for n_, x, y, s, t in W.TENTS:
        put(n_, x, y, s, 0.0, turn=t)
    # the title looks over the station at the fair: no crown stands in that (on its right some stay)
    e, a, _ = track.title(0.5)
    way = math.atan2(a[1] - e[1], a[0] - e[0])

    def hides(q):
        if not q[0].startswith(("Tree", "Palm")):
            return False
        d, turn = math.hypot(q[1] - e[0], q[2] - e[1]), math.atan2(q[2] - e[1], q[1] - e[0]) - way
        turn = math.degrees((turn + math.pi) % TAU_ - math.pi)
        return d < 5 or d < 44 and -13 < turn < 44 and q[3] + 6.6 * q[5] > e[2] - d * 0.13
    return [q for q in out if not hides(q)]


if __name__ == "__main__":
    import collections
    s = scene()
    print(len(s), collections.Counter(q[0] for q in s))
