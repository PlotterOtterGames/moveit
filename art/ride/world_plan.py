"""Where everything of Lunapark!'s fair is: the land and what stands on it (plain numpy; world.py builds it in Blender). Places: x right, y toward the sea, z up."""
import numpy as np


def smooth(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def cloudy(x, y, seed=0):
    """Soft noise for whole fields, about -1 .. 1."""
    x, y = np.asarray(x, np.float64), np.asarray(y, np.float64)
    i, j = np.floor(x), np.floor(y)
    f, g = x - i, y - j
    f, g = f * f * f * (f * (f * 6 - 15) + 10), g * g * g * (g * (g * 6 - 15) + 10)

    def h(a, b):
        s = np.sin(a * 127.1 + b * 311.7 + seed * 74.7) * 43758.5453
        return (s - np.floor(s)) * 2 - 1
    return (h(i, j) * (1 - f) + h(i + 1, j) * f) * (1 - g) + (h(i, j + 1) * (1 - f) + h(i + 1, j + 1) * f) * g


def shore(x):
    """How far out the land goes there."""
    x = np.asarray(x, float)
    return 97 + 3.0 * np.sin(x * 0.045 + 1.0) + 1.2 * np.sin(x * 0.12) - 5.0 * np.exp(-((x + 2) / 11.0) ** 2)      # (a little cove where the ride goes through the water)


def land(x, y):
    """The hill the ride comes down from (the station on its right shoulder), the fair on the flat, woods left and right, the shore."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    h = 2.4 + 9.0 * (1 - smooth(-20, 30, y + 0.06 * np.abs(x)))
    h = h + 4.0 * smooth(42, 80, -x) * (1 - smooth(60, 100, y)) + 6.0 * smooth(40, 78, x) * (1 - smooth(46, 98, y))
    h = h + 0.35 * cloudy(x * 0.09, y * 0.09, 3) * smooth(4, 14, y)
    # the station's terrace
    d = np.hypot((x - 50) * 0.55 + (y - 6) * 0.32, (y - 6) * 0.85 - (x - 50) * 0.46)
    h = h + (11.2 - h) * (1 - smooth(9.0, 24.0, d))
    s = shore(x)
    return h - (h + 3.2) * smooth(-17, 9, y - s)


SPOTS = [("wheel", 45, 66, 11.5), ("carousel", -20.5, 33.5, 6.0), ("green", 20.5, 54, 3.6), ("big", -8, 75, 6.0), ("blue", -25, 72, 4.0), ("sun", 13, 78, 3.8), ("coral", 6.5, 45, 4.0)]

# what stands where (tents: which model, how it is turned: its door)
TENTS = [("TentBig", -8, 75, 1.0, 12), ("TentSky", -25, 72, 1.0, -20), ("TentSun", 13, 78, 1.0, 30), ("TentCoral", 6.5, 45, 1.0, 160), ("TentTeal", 20.5, 54, 1.0, 200),
         ("TentSun", -47, 49, 1.0, 100), ("TentSky", 26, 80, 0.9, 20)]
WHEEL, WHEEL_TURN = (45.0, 66.0), -24.0
CAROUSEL, CAROUSEL_SIZE = (-20.5, 33.5), 0.95
CARTS = [(1.5, 71.0, 200), (-16.0, 64.5, 30), (28.5, 71.0, 140), (-13.0, 46.5, 60)]
PATHS = [[(-60, 47), (-47, 53), (-38, 51), (-30, 63), (-17, 67), (-4, 68), (6, 72), (20, 72), (33, 72), (38, 62), (33, 50), (28, 40)],
         [(-17, 67), (-16, 80), (-8, 86), (6, 86), (20, 86), (33, 80), (33, 72)],
         [(6, 72), (9, 60), (13, 50), (10, 40), (22, 36), (28, 40), (40, 46), (70, 44)],
         [(-30, 63), (-30, 50), (-20.5, 42)], [(9, 60), (0, 52), (-8, 48), (-20.5, 42)], [(20, 86), (20, 98)], [(-8, 86), (-10, 98)]]


def path_far(x, y):
    """How far the nearest path is."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    d = np.full(np.broadcast(x, y).shape, 1e9)
    for p in PATHS:
        for (a, b), (c, e) in zip(p, p[1:]):
            t = np.clip(((x - a) * (c - a) + (y - b) * (e - b)) / ((c - a) ** 2 + (e - b) ** 2), 0, 1)
            d = np.minimum(d, np.hypot(x - a - t * (c - a), y - b - t * (e - b)))
    return d
