"""The brush dabs on Yjet!'s ground (2026-12-24): yjet_dabs.png, 512 px, seamless: R broad short strokes one over the other (they make a shore, a wood's
edge ragged like paint), G finer ones, lighter and darker, both
about a half on average; B the sea's glints, few thin bows that taper to nothing. Numbers, not colours.   (seconds)"""
import math
import os

import cv2
import numpy as np

GAME = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "MoveItGames", "Assets", "Games", "Space", "Art")
N = 512


def strokes(count, long_, wide, seed, soft):
    rng = np.random.default_rng(seed)
    out = np.full((N, N), 0.5, np.float32)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    for _ in range(count):
        cx, cy, v = rng.uniform(0, N), rng.uniform(0, N), rng.uniform(0, 1)
        a = rng.normal(0.35, 0.55)
        l, w = long_ * rng.uniform(0.6, 1.3), wide * rng.uniform(0.6, 1.3)
        r = int(l + w + 4)
        x0, y0 = int(cx) - r, int(cy) - r
        ix, iy = (np.arange(x0, x0 + 2 * r) % N), (np.arange(y0, y0 + 2 * r) % N)
        gx, gy = np.meshgrid(np.arange(2 * r) + x0 - cx, np.arange(2 * r) + y0 - cy)
        u, t = gx * math.cos(a) + gy * math.sin(a), -gx * math.sin(a) + gy * math.cos(a)
        t = t + 0.0016 * u * u / max(1, wide) * 6
        d = np.maximum(np.abs(u) / l, 0) ** 2.4 + (np.abs(t) / w) ** 2.4
        k = np.clip((1 - d) / soft, 0, 1)
        k *= 0.82 + 0.18 * np.sin(t * 2.2 / wide * 3.0 + rng.uniform(0, 6))      # (the brush's hairs)
        q = out[np.ix_(iy, ix)]
        out[np.ix_(iy, ix)] = q + (v - q) * k * 0.85
    return out


def level(m):
    r = np.argsort(np.argsort(m.ravel())).reshape(m.shape) / m.size      # evenly spread, then drawn to the middle a little
    return 0.5 + (r - 0.5) * (0.55 + 0.9 * np.abs(r - 0.5))


def bows(count, seed):
    """Light on small waves: thin bows, all lying much the same way, none over another."""
    rng = np.random.default_rng(seed)
    out, at = np.zeros((N, N), np.float32), []
    while len(at) < count:
        c = rng.uniform(0, N, 2)
        d = [np.hypot(*((np.abs(c - o) + N / 2) % N - N / 2)) for o in at]
        if d and min(d) < 0.62 * N / math.sqrt(count):
            continue
        at.append(c)
        l, w, a, bend = rng.uniform(15, 34), rng.uniform(1.5, 2.7), rng.normal(0, 0.12), rng.uniform(0.006, 0.013)
        r = int(l + 14)
        x0, y0 = int(c[0]) - r, int(c[1]) - r
        gx, gy = np.meshgrid(np.arange(2 * r) + x0 - c[0], np.arange(2 * r) + y0 - c[1])
        u, t = gx * math.cos(a) + gy * math.sin(a), -gx * math.sin(a) + gy * math.cos(a)
        thick = w * np.clip(1 - (u / l) ** 2, 0, 1)
        k = np.clip(thick - np.abs(t - bend * u * u) + 0.5, 0, 1) * np.clip(thick, 0, 1)
        ix, iy = np.arange(x0, x0 + 2 * r) % N, np.arange(y0, y0 + 2 * r) % N
        out[np.ix_(iy, ix)] = np.maximum(out[np.ix_(iy, ix)], k)
    return out


big, small = level(strokes(1500, 34, 10, 3, 0.5)), level(strokes(9000, 11, 3.4, 8, 0.6))
im = np.dstack([(bows(46, 5) * 255).astype(np.uint8), (small * 255).astype(np.uint8), (big * 255).astype(np.uint8)])
cv2.imwrite(os.path.join(GAME, "yjet_dabs.png"), im)
cv2.imwrite(os.path.join(os.path.dirname(os.path.abspath(__file__)), "out", "dabs.png"), np.concatenate([np.dstack([im[..., 2]] * 3), np.dstack([im[..., 1]] * 3), np.dstack([im[..., 0]] * 3)], 1))
