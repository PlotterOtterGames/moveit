"""The fair on its meadow, as it lies behind a stall: tents, the carousel, the big wheel over the trees, people on the way."""
import math

import numpy as np

import fair
import lk
import vk
from lk import CORAL, CREAM, SKY, SUN, TEAL, Cage, V, at, ease, grow, mix, rounded, smooth

def land(x, y):
    x, y = np.asarray(x, float), np.asarray(y, float)
    return 0.7 * smooth(5, 22, y) + 3.6 * smooth(24, 70, y) + 1.4 * smooth(9, 30, np.abs(x)) * smooth(4, 20, y) + 0.12 * lk.cloudy(x * 0.25, y * 0.25, 3) * smooth(2, 7, y)


def make(rnd, fence=True, clear=5.0):
    x, y = np.meshgrid(np.linspace(-70, 70, 700), np.concatenate([np.linspace(-5, 12, 260), np.linspace(12.2, 120, 300)]))
    g1, g2, g3 = [np.array(vk.rgb(c)) for c in ("#6CC457", "#B2E063", "#38995E")]
    a = 0.5 + 0.60 * lk.cloudy(x * 0.16, y * 0.2, 11) + 0.2 * lk.cloudy(x * 0.6, y * 0.8, 12)
    c = g1 + (g2 - g1) * smooth(0.40, 0.95, a)[..., None] + (g3 - g1) * (0.8 * smooth(0.50, 0.02, a))[..., None]
    c = c * (1 + 0.05 * lk.cloudy(x * 9, y * 3, 21) * smooth(30, 5, y))[..., None]
    d = np.abs(y - 6.4 - 0.9 * np.sin(x * 0.22 + 0.5)) + 0.16 * lk.cloudy(x * 1.6, y * 1.6, 7)
    on = 1 - smooth(1.15, 1.26, d)
    c = c + (np.array(vk.rgb("#FFD9A0")) * (1 + 0.03 * lk.cloudy(x * 5, y * 5, 5))[..., None] - c) * on[..., None]
    lk.sheet("Lawn", x, y, land(x, y), c)
    fair.g = lambda x, y: float(land(x, y))
    g = fair.g
    fair.carousel(-8.6, 19.0, 0.82)
    fair.tent(7.0, 17.0, 2.9, 3.3, SUN, 6)
    fair.tent(13.5, 25.0, 3.4, 3.9, SKY, -8)
    fair.tent(-19.5, 27.0, 3.4, 3.9, TEAL, 16)
    fair.wheel(4.5, 52, 14, 11.5)
    import beach  # noqa: E402
    W = [beach.watcher(i, stands=True) for i in range(7)]
    for o in W:
        o.location = (0, 0, -300)
    for i, (x, y, t) in enumerate(((-4.6, 6.6, 70), (-3.8, 6.3, -60), (3.4, 7.0, 90), (9.0, 7.4, 20), (0.6, 12.6, 160), (-10.5, 11.0, 30), (3.4, 14.5, 200), (12.5, 16.0, 120), (-3.6, 16.2, 210))):
        lk.twin(W[i % 7], x, y, g(x, y), t, 1.25)
    for i in range(420):
        x, y = rnd.uniform(-60, 60), rnd.uniform(14, 74)
        if any(math.hypot(x - a, y - b) < r for a, b, r in ((-8.6, 19, 8), (7, 17, 5), (13.5, 25, 5.5), (-19.5, 27, 5.5), (4.5, 52, 8))) or (abs(x) < 12 + 0.12 * y and y < 40) or rnd.random() < 0.35:
            continue
        grow("TreeRound" if rnd.random() < 0.85 else "PalmTall", x, y, g(x, y) - 0.1, rnd.uniform(0, 360), rnd.uniform(0.8, 1.25))
    for i in range(80):
        x, y = rnd.uniform(-22, 22), rnd.choice((rnd.uniform(2.9, 4.6), rnd.uniform(8.6, 13)))
        if y < 5 and abs(x) < clear:
            continue
        grow(rnd.choice(("FlowerBed", "BushFlower", "FlowersA", "GrassTall", "FlowerBedSun")), x, y, g(x, y) - 0.03, rnd.uniform(0, 360), rnd.uniform(0.8, 1.2))
    for x, y, n, s in ((-4.9, 2.5, "BushFlower", 1.0), (4.9, 2.4, "FlowerBedSun", 1.1), (-6.2, 3.4, "TreeRound", 0.55), (6.6, 3.8, "TreeRound", 0.6)):
        grow(n, x, y, g(x, y) - 0.03, x * 40, s)
    if fence:
        # a low white fence between the patch and the way
        p = Cage("Fence")
        white = lambda q, n, i, j: mix("#CFC3DF", "#FFFFFF", ease(0.45 + 0.3 * n.y + 0.35 * n.z))
        for i, x in enumerate(np.arange(-9.0, 9.1, 0.36)):
            rounded(p, (x, 0.42, -3.7), (0.20, 0.92, 0.05), 0.024, paint=white)
            p.rows([[(x - 0.10, 0.86, -3.7 + z), (x + 0.10, 0.86, -3.7 + z)] for z in (-0.025, 0.025)] and [[(x - 0.098, 0.86, -3.675), (x + 0.098, 0.86, -3.675), (x + 0.098, 0.86, -3.725), (x - 0.098, 0.86, -3.725)], [(x - 0.010, 0.99, -3.675), (x + 0.010, 0.99, -3.675), (x + 0.010, 0.99, -3.725), (x - 0.010, 0.99, -3.725)]], paint=white)
        for y in (0.28, 0.66):
            rounded(p, (0, y, -3.745), (18.6, 0.09, 0.04), 0.018, paint=white)
        p.finish(0)
    for n, x, y, z, s, t in (("Cloud0", -190, 500, 118, 4.6, 8), ("Cloud1", 60, 560, 150, 4.6, 0), ("Cloud2", 260, 520, 125, 4.6, -6)):
        grow(n, x, y, z, t, s)
    return g
