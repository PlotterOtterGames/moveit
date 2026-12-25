"""The sand's grain and the water's glitter (2026-12-25), as code: two small pictures that repeat without a seam.

volley_sand.png (R: ripples the wind made; G: trodden sand, soft pits and little heaps; B: single grains that catch the sun; 0.5 = as the corner says)
volley_sea.png  (R: the lace of foam; G: long glints)
    python tools/volley/sand.py"""
import os

import numpy as np
from PIL import Image

ART = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "MoveItGames", "Assets", "Games", "Volley", "Art"))
N = 512
rng = np.random.default_rng(7)
Y, X = np.mgrid[0:N, 0:N] / N


def noise(cells, seed):
    """Soft noise that repeats: random numbers on a ring of cells, a smooth curve between them."""
    r = np.random.default_rng(seed).random((cells, cells))
    fx, fy = X * cells, Y * cells
    i, j = np.floor(fx).astype(int), np.floor(fy).astype(int)
    u, v = fx - i, fy - j
    u, v = u * u * u * (u * (u * 6 - 15) + 10), v * v * v * (v * (v * 6 - 15) + 10)
    a = lambda q, w: r[(j + w) % cells, (i + q) % cells]
    return (a(0, 0) * (1 - u) + a(1, 0) * u) * (1 - v) + (a(0, 1) * (1 - u) + a(1, 1) * u) * v


def lit(h, much):
    """A height as light: the sun low from the left and behind (the picture's x and y are the beach's x and z)."""
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * N / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * N / 2
    return -(dx * 0.67 + dy * 0.74) * much


# ripples: waves that wander and fork
bend = (noise(3, 1) - 0.5) * 1.5 + (noise(7, 2) - 0.5) * 0.5
w = 2 * np.pi * (Y * 9 + bend * 1.0)
rip = np.sin(w + 0.55 * np.sin(w)) * (0.55 + 0.45 * noise(4, 3))
ripples = lit(rip * 0.010, 0.9) + (noise(6, 4) - 0.5) * 0.10

# trodden: pits with a rim, in all sizes, over each other
h = np.zeros((N, N))
for k in range(230):
    x, y, r = rng.random(), rng.random(), rng.uniform(0.018, 0.045)
    a, e = rng.uniform(0, np.pi), rng.uniform(1.0, 1.9)
    dx, dy = (X - x + 0.5) % 1 - 0.5, (Y - y + 0.5) % 1 - 0.5
    p, q = dx * np.cos(a) + dy * np.sin(a), (-dx * np.sin(a) + dy * np.cos(a)) * e
    d = np.sqrt(p * p + q * q) / r
    foot = -np.exp(-(d * 1.15) ** 4) + 0.55 * np.exp(-((d - 1.25) / 0.33) ** 2)
    keep = np.clip(1.6 - d, 0, 1)
    h = h * (1 - 0.75 * np.clip(1.25 - d, 0, 1)) + foot * r * 0.20
trod = lit(h, 0.85) + (noise(9, 5) - 0.5) * 0.10

fine = rng.random((N, N))
fine = (fine + np.roll(fine, 1, 0) + np.roll(fine, 1, 1)) / 3 - 0.5
grain = np.clip((rng.random((N, N)) - 0.992) / 0.008, 0, 1)
grain = np.maximum(grain, 0.6 * np.roll(grain, 1, 1))


def eight(a):
    return np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8)


a = np.stack([0.5 + 0.42 * np.tanh(ripples * 1.5) + 0.07 * fine, 0.5 + 0.42 * np.tanh(trod * 1.5) + 0.07 * fine, grain], 2)
print("sand: mean", a.mean((0, 1)).round(3), "spread", a.std((0, 1)).round(3))
Image.fromarray(eight(a)[::-1]).save(os.path.join(ART, "volley_sand.png"))

# foam: the edges between cells
pts = rng.random((70, 2))
near = np.full((2, N, N), 9.0)
for x, y in pts:
    dx, dy = (X - x + 0.5) % 1 - 0.5, (Y - y + 0.5) % 1 - 0.5
    d = np.sqrt(dx * dx + dy * dy) + 0.02 * (noise(8, 11) - 0.5)
    first = np.minimum(near[0], d)
    near[1] = np.where(d < near[0], near[0], np.minimum(near[1], d))
    near[0] = first
lace = np.clip(1 - (near[1] - near[0]) / 0.030, 0, 1) ** 0.8 * (0.45 + 0.55 * noise(5, 12))
lace = np.clip(lace + 0.5 * np.clip(noise(14, 13) - 0.62, 0, 1) * 2, 0, 1)
g = noise(5, 21) * 0.5 + noise(11, 22) * 0.3 + noise(23, 23) * 0.2
glint = np.clip((g - 0.56) / 0.12, 0, 1)
Image.fromarray(eight(np.stack([lace, glint, np.zeros_like(lace)], 2))[::-1]).save(os.path.join(ART, "volley_sea.png"))
