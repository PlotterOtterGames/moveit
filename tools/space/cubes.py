"""Yjet!'s planets as ground one can fly over (2026-12-24): tools/space/heights.py's eight height maps (the planets are coloured by them) made again on
the six faces of a cube: no seam, no pinched poles, however low one flies.

    motion-service-py/.venv/Scripts/python tools/space/cubes.py            the ground from the maps (seconds)
    motion-service-py/.venv/Scripts/python tools/space/cubes.py --paint    the maps themselves anew too (~1 minute, four at once)

Assets/Games/Space/Art/planet_faces.png: 9 maps (rows; the ninth is the clouds) x 6 faces of 512 x 512 (the game takes them as an array of 54), what the game
paints a planet from. Assets/Games/Space/Art/planet_heights.bytes: the eight maps at the corners of the ground's mesh (6 x 129 x 129, 16 bits, the
faces' edges the same on both sides), what it is shaped from. A face's rows and columns as Unity's cube maps have them (`directions`).
"""
import argparse
import os
import sys
import time
from concurrent.futures import ProcessPoolExecutor

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import heights as hs  # noqa: E402

FACE, GRID = 512, 129


def directions(n, corners=False):
    """(6, n, n, 3): where every texel (or corner) of the faces +X -X +Y -Y +Z -Z looks, row 0 at the top."""
    a = np.linspace(-1, 1, n) if corners else (np.arange(n) + 0.5) / n * 2 - 1
    u, v = np.meshgrid(a, a)
    one = np.ones_like(u)
    f = [(one, -v, -u), (-one, -v, u), (u, one, v), (u, -one, -v), (u, -v, one), (-u, -v, -one)]
    d = np.stack([np.stack(q, -1) for q in f])
    return (d / np.linalg.norm(d, axis=-1, keepdims=True)).astype(np.float32)


def look_up(faces, d):
    """The faces' value in the directions d (bilinear inside a face)."""
    n = faces.shape[1]
    a = np.abs(d)
    ax = a.argmax(-1)
    s = np.take_along_axis(d, ax[..., None], -1)[..., 0] >= 0
    face = ax * 2 + (~s)
    m = np.take_along_axis(a, ax[..., None], -1)[..., 0]
    x, y, z = d[..., 0] / m, d[..., 1] / m, d[..., 2] / m
    u = np.choose(face, [-z, z, x, x, x, -x])
    v = np.choose(face, [-y, -y, z, -z, -y, -y])
    c, r = (u + 1) * n / 2 - 0.5, (v + 1) * n / 2 - 0.5
    c0, r0 = np.clip(np.floor(c), 0, n - 2).astype(int), np.clip(np.floor(r), 0, n - 2).astype(int)
    fc, fr = np.clip(c - c0, 0, 1), np.clip(r - r0, 0, 1)
    g = lambda i, j: faces[face, i, j]
    return (g(r0, c0) * (1 - fc) + g(r0, c0 + 1) * fc) * (1 - fr) + (g(r0 + 1, c0) * (1 - fc) + g(r0 + 1, c0 + 1) * fc) * fr


def one(k):
    t = time.time()
    p = directions(FACE).reshape(6 * FACE, FACE, 3)
    lat, lon = np.arcsin(np.clip(p[..., 1], -1, 1)), np.arctan2(p[..., 2], p[..., 0])
    if k == 8:
        q = hs.warp(hs.swirl(p, 7, 320), 0.35, 1.7, 300)
        c = hs.fbm(hs.warp(np.stack([q[..., 0], q[..., 1] * 3.4, q[..., 2]], -1), 0.28, 2.3, 310), 1.9, 7, 311) + 0.22 * hs.fbm(p, 8.5, 4, 312)
        thr, spread = np.percentile(c, 60), np.std(c) * 0.75
        h = hs.ss(thr - spread * 0.3, thr + spread, c)
    else:
        h = [hs.continents, hs.islands, hs.craters, hs.cells, hs.swirls, hs.dunes, None, hs.facets][k](p) if k != 6 else hs.bands(p, lat, lon)
    return k, (np.clip(h, 0, 1).reshape(6, FACE, FACE) * 255 + 0.5).astype(np.uint8), time.time() - t


def ground(h, soft):
    """A map's big shapes at the ground's corners: a soft average round every one (what is finer than the mesh stays paint)."""
    d = directions(GRID, True)
    t = np.cross(d, np.where(np.abs(d[..., 1:2]) < 0.8, np.array([[[0, 1, 0]]], np.float32), np.array([[[1, 0, 0]]], np.float32)))
    t /= np.linalg.norm(t, axis=-1, keepdims=True)
    b = np.cross(d, t)
    grid, whole = look_up(h, d) * 1.0, 1.0
    for k in range(1, 8):
        r, n = soft * k * 0.36, 5 + 3 * k
        w = np.exp(-0.5 * (k * 0.36) ** 2) * 2 * np.pi * k * 0.36 * 0.36 / (0.36 * 0.36 * np.pi) / n * 1.0
        for i in range(n):
            a = 2 * np.pi * (i + 0.5 * (k % 2)) / n
            grid = grid + w * look_up(h, d + (t * np.cos(a) + b * np.sin(a)) * r)
            whole += w
    grid /= whole
    # a corner two or three faces share is one place: one height
    same = {}
    for f, r, c in np.ndindex(6, GRID, GRID):
        if r in (0, GRID - 1) or c in (0, GRID - 1):
            same.setdefault(tuple(np.round(d[f, r, c] * 4000 + 0.3137).astype(int)), []).append((f, r, c))
    for q in same.values():
        m = np.mean([grid[i] for i in q])
        for i in q:
            grid[i] = m
    # the softening took the highest and the lowest: they come back
    lo, hi = np.percentile(grid, 0.3), np.percentile(grid, 99.8)
    return np.clip((grid - lo) / (hi - lo), 0, 1) if soft > 0.02 else grid


# how soft each one's ground is (radians, a sigma): stripes and swirls more, or it would be all needles
SOFT = dict(continents=0.026, islands=0.026, craters=0.019, cells=0.018, swirls=0.036, dunes=0.030, bands=0.030, facets=0.020)

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--paint", action="store_true", help="draw the maps themselves anew too (a minute); without it only the ground is shaped from them (seconds)")
    a = ap.parse_args()
    png = os.path.join(hs.ART, "planet_faces.png")
    if a.paint or not os.path.exists(png):
        faces = {}
        with ProcessPoolExecutor(4) as ex:
            for k, h, s in ex.map(one, range(9)):
                faces[k] = h
                print((hs.NAMES + ["clouds"])[k], f"{s:.0f} s", flush=True)
        cv2.imwrite(png, np.concatenate([np.concatenate(list(faces[k]), 1) for k in range(9)], 0), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    faces = cv2.imread(png, cv2.IMREAD_GRAYSCALE).reshape(9, FACE, 6, FACE).transpose(0, 2, 1, 3).astype(np.float32) / 255
    with ProcessPoolExecutor(4) as ex:
        grids = list(ex.map(ground, [faces[k] for k in range(8)], [SOFT[n] for n in hs.NAMES]))
    with open(os.path.join(hs.ART, "planet_heights.bytes"), "wb") as f:
        for g in grids:
            f.write((np.clip(g, 0, 1) * 65535 + 0.5).astype("<u2").tobytes())
    os.makedirs(hs.OUT, exist_ok=True)
    cv2.imwrite(os.path.join(hs.OUT, "faces.png"), np.concatenate([np.concatenate(list(faces[k]), 1)[::4, ::4] * 255 for k in range(9)], 0))
    cv2.imwrite(os.path.join(hs.OUT, "ground.png"), np.concatenate([np.concatenate(list(g), 1) * 255 for g in grids], 0))
