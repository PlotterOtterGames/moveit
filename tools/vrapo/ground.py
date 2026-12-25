"""The valley floor's detail (2026-12-23), one seamless 512 x 512 picture the ground reads once a pixel (Tundu/VrapoGround): 4.4 m across (two lanes)
by 4.8 m along (five fit a stretch of the valley). After the old valley's (tools/runner/ground.py), without the footprints: they looked like
things to collect.

    R  the grass's dabs and blades (0.5: as painted)
    G  the path (0.5: bare earth): pebbles light with a dark rim, a few cracks
    B  a soft wobble: the ragged edge between path and grass

python tools/vrapo/ground.py [--preview]  ->  Assets/Games/Runner/Art/vrapo_ground.png"""
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Runner", "Art")
N = 512


def noise(rng, scale):
    f = np.fft.fft2(rng.standard_normal((N, N)))
    ky, kx = np.fft.fftfreq(N)[:, None], np.fft.fftfreq(N)[None, :]
    y = np.real(np.fft.ifft2(f * np.exp(-(np.sqrt(kx * kx + ky * ky) * scale) ** 2 * 4.0)))
    y -= y.min()
    return y / max(1e-9, y.max())


def stamp(img, x, y, draw):
    for dx in (-N, 0, N):
        for dy in (-N, 0, N):
            draw(img, x + dx, y + dy)


def main():
    rng = np.random.default_rng(20261223)
    r = 0.5 + 0.22 * (noise(rng, 22) - 0.5) + 0.14 * (noise(rng, 6) - 0.5)
    blades = np.zeros((N, N), np.float32)
    for _ in range(1300):
        length, a, v = rng.uniform(7, 18), rng.uniform(-0.5, 0.5) - math.pi / 2, rng.choice([1.0, -1.0], p=[0.55, 0.45]) * rng.uniform(0.10, 0.24)
        stamp(blades, rng.uniform(0, N), rng.uniform(0, N), lambda im, x, y: cv2.line(im, (int(x * 4), int(y * 4)), (int((x + math.cos(a) * length) * 4), int((y + math.sin(a) * length) * 4)), float(v), 5, cv2.LINE_AA, shift=2))
    r = np.clip(r + blades, 0.12, 0.92)
    g = 0.5 + 0.10 * (noise(rng, 30) - 0.5) + 0.05 * (noise(rng, 5) - 0.5)
    cracks = np.zeros((N, N), np.float32)
    for _ in range(9):
        x, y, a, pts = rng.uniform(0, N), rng.uniform(0, N), rng.uniform(0, 2 * math.pi), []
        for _k in range(rng.integers(4, 8)):
            pts.append((x, y))
            a += rng.uniform(-0.6, 0.6)
            s = rng.uniform(8, 18)
            x, y = x + math.cos(a) * s, y + math.sin(a) * s
        stamp(cracks, *pts[0], lambda im, ox, oy: cv2.polylines(im, [np.array([[(u - pts[0][0] + ox) * 4, (v - pts[0][1] + oy) * 4] for u, v in pts], np.int32)], False, -0.17, 3, cv2.LINE_AA, shift=2))
    g += cracks
    peb = np.zeros((N, N), np.float32)
    for _ in range(105):
        s, q, t, v = rng.uniform(2.4, 7.2), rng.uniform(0.75, 1.3), rng.uniform(0, 180), rng.uniform(0.20, 0.34)

        def one(im, x, y):
            c = (int(x * 4), int(y * 4))
            cv2.ellipse(im, (c[0] + 4, c[1] + 6), (int(s * q * 4 + 4), int(s * 4 + 4)), t, 0, 360, -0.16, -1, cv2.LINE_AA, shift=2)
            cv2.ellipse(im, c, (int(s * q * 4), int(s * 4)), t, 0, 360, v, -1, cv2.LINE_AA, shift=2)
            cv2.ellipse(im, (c[0] - 3, c[1] - 4), (int(s * q * 2.2), int(s * 2.0)), t, 0, 360, v + 0.09, -1, cv2.LINE_AA, shift=2)
        stamp(peb, rng.uniform(0, N), rng.uniform(0, N), one)
    g = np.clip(np.where(peb != 0, 0.5 + peb, g), 0.08, 0.95)
    b = noise(rng, 40) * 0.7 + noise(rng, 12) * 0.3
    b = (b - b.min()) / (b.max() - b.min())
    im = np.dstack([r - r.mean() + 0.5, g - g.mean() + 0.5, b - b.mean() + 0.5])
    Image.fromarray((np.clip(im, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(ART, "vrapo_ground.png"))
    if "--preview" in sys.argv:
        os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
        path = np.array([0.93, 0.72, 0.44]) * (0.5 + im[..., 1:2])
        grass = np.array([0.42, 0.75, 0.32]) * (0.72 + 0.56 * im[..., :1])
        Image.fromarray((np.clip(np.hstack([path, grass, np.dstack([im[..., 2]] * 3)]), 0, 1) * 255).astype(np.uint8)).save(os.path.join(HERE, "out", "ground.png"))


main()
