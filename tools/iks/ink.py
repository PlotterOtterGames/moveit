"""Iks!'s paint (2026-12-25): thick wet strokes and splats, made as a height of paint and lit once (light from the upper left, a gloss on the wet ridges). Grey pictures: R how
light the paint is there (0.5 = its own colour), G the gloss on it, B the dark edge it throws on what is under it, A the paint. The game gives them their colour
(red: don't touch, green: touch).
    motion-service-py/.venv/Scripts/python tools/iks/ink.py [--preview]   ->  Assets/Games/Iks/Art/iks_ink.png
On the sheet (2048 x 1024; IksInk.cs has the same numbers): five short strokes (400 x 128) for the Xs, two of 768, two of 1264 (Os, letters), one of 2040 (bars), six splats of 256, four drops
of 64. Each stroke whole, from where the brush lands to where it lifts: the game lays it along the way and shows as much of it as is painted."""
import os
import sys

import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Iks", "Art")
W, H, ROW, SPLAT, SHORT, MEDIUM, LONG = 2048, 1024, 128, 256, 400, 768, 1264


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(shape, sx, sy, seed):
    n = np.random.default_rng(seed).normal(size=shape).astype(np.float32)
    n = cv2.GaussianBlur(n, (0, 0), sigmaX=sx, sigmaY=sy, borderType=cv2.BORDER_REPLICATE)
    return n / (n.std() + 1e-9)


def lit(h, a, gloss=1.0, bump=1.0):
    """Paint of the height h (px) where a says: its shade, gloss and edge."""
    h = cv2.GaussianBlur(h, (0, 0), 0.8)
    gx, gy = cv2.Sobel(h, cv2.CV_32F, 1, 0, ksize=3) / 8 * bump, cv2.Sobel(h, cv2.CV_32F, 0, 1, ksize=3) / 8 * bump
    n = np.dstack([-gx, -gy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    L = np.array([-0.45, -0.62, 0.64]); L /= np.linalg.norm(L)
    d = (n @ L).clip(0, 1)
    shade = 0.5 + 0.62 * (d - L[2])
    half = L + np.array([0, 0, 1]); half /= np.linalg.norm(half)
    s = (n @ half).clip(0, 1) ** 70 * gloss
    # not on the flat: only where a ridge or an edge turns to the light
    flat = float((np.array([0, 0, 1]) @ half).clip(0, 1) ** 70) * gloss
    s = np.clip((s - flat * 1.15) / max(1e-3, gloss - flat), 0, 1)
    s = cv2.GaussianBlur(s, (0, 0), 0.7)
    edge = cv2.GaussianBlur(a, (0, 0), 5.0)
    edge = np.roll(np.roll(edge, 4, 0), 2, 1) * (1 - a)
    return np.dstack([shade.clip(0, 1), s, edge.clip(0, 1), a.clip(0, 1)])


def stroke(seed, wide):
    """A stroke along x, ROW high and `wide` long: the brush lands in a full round blob, drags a few broad ridges along, lifts off in some of its bristles. It is seen some 60 px
    high on the television: few and soft ridges, one long gloss, a bead of paint along its edges."""
    S = 2
    n, w = ROW * S, wide * S
    y, x = np.mgrid[0:n, 0:w].astype(np.float32)
    v, u, end = (y + 0.5) / n * 2 - 1, x / n, w / n              # across -1 .. 1, along in widths
    ux = u[0]
    edge = lambda k: noise((1, w), 0.55 * n, 1, seed + k)[0] * 0.030 + noise((1, w), 0.16 * n, 1, seed + k + 1)[0] * 0.012
    half = np.full(w, 0.78, np.float32)
    r = 0.42
    half *= np.sqrt(np.clip(1 - (1 - np.clip((ux - 0.07) / r, 0, 1)) ** 2, 0, 1)) * (1 + 0.09 * np.exp(-((ux - 0.50) / 0.30) ** 2))
    tail = smooth(end - min(1.25, 0.42 * end), end - 0.08, ux)
    half *= 1 - 0.16 * tail
    top, bot = -half + edge(0) * smooth(0.07, 0.4, ux), half + edge(5) * smooth(0.07, 0.4, ux)
    inside = np.minimum(v - top[None], bot[None] - v)
    a = smooth(0.0, 0.035, inside) * smooth(0.06, 0.09, u)
    ridge = noise((n, w), 1.6 * n, 0.055 * n, seed + 10)
    wander = noise((1, w), 0.9 * n, 1, seed + 11)[0] * 0.022 * n
    ridge = cv2.remap(ridge, x, np.clip(y + wander[None], 0, n - 1), cv2.INTER_LINEAR)
    # the end: the bristles lift one after the other, each strand of paint as long as it is
    strand = noise((n, 1), 1, 0.060 * n, seed + 12)
    strand = (strand - strand.min()) / (np.ptp(strand) + 1e-9)
    strand = np.sqrt(strand)                                       # (round ends, narrow gaps: paint, not torn paper)
    reach = end - 0.10 - 0.44 * min(1.0, end / 4) * (1 - strand) - 0.16 * np.clip(np.abs(v[:, :1]) / 0.78, 0, 1) ** 3
    a *= smooth(reach + 0.03, reach - 0.05, u)
    a = smooth(0.30, 0.70, cv2.GaussianBlur(a, (0, 0), 0.018 * n))
    inside = np.minimum(inside, (reach - u) * 1.6)                   # the end is as round as the sides
    cushion = np.sqrt(np.clip(inside / 0.34, 0, 1)) * 0.105 * n
    bead = np.exp(-((inside - 0.15) / 0.085) ** 2) * 0.026 * n
    pool = np.exp(-(((u - 0.46) / 0.40) ** 2 + (v / 0.50) ** 2)) * 0.040 * n
    h = (cushion + bead + pool + ridge * 0.0085 * n * (1 + 1.1 * tail[None])) * cv2.GaussianBlur(a, (0, 0), 0.02 * n)
    h = cv2.GaussianBlur(h, (0, 0), 0.012 * n)
    im = lit(h / S, a, 1.0, 1.9)
    return im.reshape(ROW, S, wide, S, 4).mean((1, 3))


def splat(seed, n=SPLAT):
    """A blob of thrown paint: a round middle, arms with drops at their ends, a few drops on their own, two that run down."""
    S = 2
    m = n * S
    y, x = np.mgrid[0:m, 0:m].astype(np.float32)
    rng = np.random.default_rng(seed)
    f = np.zeros((m, m), np.float32)
    c = m / 2

    def ball(px, py, r, k=1.0):
        nonlocal f
        f += k * np.clip(1 - ((x - px) ** 2 + (y - py) ** 2) / (r * 2.0) ** 2, 0, 1) ** 2 * 1.78
    ball(c, c * 0.96, m * 0.180)
    for i in range(5):
        a = rng.uniform(0, 6.283)
        ball(c + np.cos(a) * m * 0.09, c * 0.96 + np.sin(a) * m * 0.09, m * rng.uniform(0.09, 0.12), 0.7)
    count = 9
    for i in range(count):
        a = (i + rng.uniform(-0.25, 0.25)) / count * 6.283
        reach = m * rng.uniform(0.22, 0.385)
        r1 = m * rng.uniform(0.022, 0.042)
        steps = 14
        for k in range(steps):
            t = k / (steps - 1)
            q = m * 0.12 + (reach - m * 0.12) * t
            ball(c + np.cos(a) * q, c * 0.96 + np.sin(a) * q, m * 0.034 * (1 - t) ** 1.3 + m * 0.012, 0.42)
        ball(c + np.cos(a) * reach, c * 0.96 + np.sin(a) * reach, r1, 1.0)
        if rng.random() < 0.55:
            q = reach + m * rng.uniform(0.045, 0.075)
            ball(c + np.cos(a + 0.05) * q, c * 0.96 + np.sin(a + 0.05) * q, m * rng.uniform(0.010, 0.017), 1.1)
    for i in range(2):      # they run down
        px = c + m * rng.uniform(-0.12, 0.12)
        long = m * rng.uniform(0.20, 0.32)
        for k in range(30):
            ball(px, c + long * k / 29, m * 0.018, 0.40)
        ball(px, c + long, m * 0.030, 0.9)
    a = smooth(0.46, 0.54, f)
    dist = cv2.distanceTransform((a > 0.5).astype(np.uint8), cv2.DIST_L2, 5)
    h = np.sqrt(np.clip(dist / (15.0 * S), 0, 1)) * 15 * S + cv2.GaussianBlur(noise((m, m), 14, 14, seed + 5), (0, 0), 2) * 1.2 * S
    h = cv2.GaussianBlur(h, (0, 0), 2.6) * a
    im = lit(h / S * 1.0, a, 1.0, 2.3)
    return im.reshape(n, S, n, S, 4).mean((1, 3))


def drop(seed, n=64):
    S = 4
    m = n * S
    y, x = np.mgrid[0:m, 0:m].astype(np.float32)
    rng = np.random.default_rng(seed)
    ang = np.arctan2(y - m / 2, x - m / 2)
    r = np.hypot((x - m / 2) * rng.uniform(0.92, 1.1), y - m / 2)
    R = m * 0.36 * (1 + 0.06 * np.sin(ang * 2 + seed) + 0.04 * np.sin(ang * 3 + 2 * seed))
    a = smooth(1.5, -1.5, r - R)
    h = np.sqrt(np.clip(1 - (r / R) ** 2, 0, 1)) * m * 0.17
    im = lit(cv2.GaussianBlur(h, (0, 0), 3) / S * 1.6, a, 1.0, 2.0)
    return im.reshape(n, S, n, S, 4).mean((1, 3))


def main():
    sheet = np.zeros((H, W, 4), np.float32)
    sheet[..., 0] = 0.5
    for k in range(5):
        sheet[4:4 + ROW, 4 + k * (SHORT + 8):4 + k * (SHORT + 8) + SHORT] = stroke(11 + 17 * k, SHORT)
    for k in range(2):
        y = (k + 1) * (ROW + 8) + 4
        sheet[y:y + ROW, 4:4 + MEDIUM] = stroke(131 + 17 * k, MEDIUM)
        sheet[y:y + ROW, 12 + MEDIUM:12 + MEDIUM + LONG] = stroke(231 + 17 * k, LONG)
    y = 3 * (ROW + 8) + 4
    sheet[y:y + ROW, 4:W - 4] = stroke(331, W - 8)
    y = 4 * (ROW + 8) + 12
    for k in range(6):
        sheet[y:y + SPLAT, k * (SPLAT + 8):k * (SPLAT + 8) + SPLAT] = splat(40 + k)
    for k in range(4):
        sheet[y:y + 64, 1600 + k * 72:1600 + k * 72 + 64] = drop(5 + k)
    # (the shade goes on under the clear edges: no light or dark seam)
    im = (sheet.clip(0, 1) * 255 + 0.5).astype(np.uint8)
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(im, "RGBA").save(os.path.join(OUT, "iks_ink.png"), optimize=True)
    if "--preview" in sys.argv:
        out = os.path.join(HERE, "out")
        os.makedirs(out, exist_ok=True)

        def paint(g, colour):
            c = np.array(colour, np.float32) / 255
            s = g[..., :1]
            col = np.where(s < 0.5, c * (0.42 + 1.16 * s), c + (1 - c) * (s - 0.5) * 0.9)
            return (col + (1 - col) * g[..., 1:2] * 0.85).clip(0, 1)
        back = np.full((H, W, 3), (0.66, 0.62, 0.58), np.float32)
        red, green = paint(sheet, (240, 58, 48)), paint(sheet, (52, 178, 82))
        mask = np.zeros((H, 1, 1)); mask[ROW + 8:2 * (ROW + 8)] = 1
        col = red * (1 - mask) + green * mask
        im = back * (1 - 0.45 * sheet[..., 2:3]) * (1 - sheet[..., 3:]) + col * sheet[..., 3:]
        Image.fromarray((im * 255).astype(np.uint8)).save(os.path.join(out, "ink.png"))
        # an X as the game puts it together, at its size and three times as big
        n = 480
        x_ = np.full((n, n, 3), (0.62, 0.60, 0.57), np.float32)
        for i, ang in enumerate((-45, 45)):
            L, Wd = 440, 140
            cut = cv2.resize(sheet[4:4 + ROW, 4 + (i + 1) * (SHORT + 8):4 + (i + 1) * (SHORT + 8) + SHORT], (L, Wd), interpolation=cv2.INTER_AREA)
            big = np.zeros((n, n, 4), np.float32); big[..., 0] = 0.5
            big[n // 2 - Wd // 2:n // 2 + Wd // 2, n // 2 - L // 2:n // 2 + L // 2] = cut
            big = cv2.warpAffine(big, cv2.getRotationMatrix2D((n / 2, n / 2), 90 - ang + 180, 1), (n, n), flags=cv2.INTER_AREA)
            x_ = x_ * (1 - 0.45 * big[..., 2:3]) * (1 - big[..., 3:]) + paint(big, (240, 58, 48)) * big[..., 3:]
        both = np.full((n, n + 200, 3), (0.62, 0.60, 0.57), np.float32)
        both[:, :n] = x_
        both[160:320, n + 20:n + 180] = cv2.resize(x_, (160, 160), interpolation=cv2.INTER_AREA)
        Image.fromarray((both.clip(0, 1) * 255).astype(np.uint8)).save(os.path.join(out, "x.png"))
    print("INK done")


if __name__ == "__main__":
    main()
