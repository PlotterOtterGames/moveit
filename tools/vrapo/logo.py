"""Vrapo!'s name (2026-12-23): the lettering of the old title (chunky rounded strokes, a sunny gradient, an orange edge, a plum outline, the "!"'s
dot an egg), each letter now a sticker of its own with its own outline, so that none runs into the next, and nothing cut off at the picture's edge."""
import math
import os
import sys

import numpy as np
from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "dress"))
from draw import INK, Piece, dilate, ellipse_pts, hexc  # noqa: E402

SUN, ORANGE, CORAL, CREAM, TEAL = "#FFDC4E", "#FF8A2A", "#FF5A4E", "#FFF6E4", "#2EC4B6"


def arc(cx, cy, r, a0, a1, n=28, ry=None):
    return [(cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * (ry or r)) for a in np.linspace(a0, a1, n)]


# letters in em (x right, y down: 0 = the capitals' top, 1 = the baseline; lower case from 0.38), as strokes; how far on
LETTERS = {
    "V": ([[(0.0, 0.04), (0.35, 0.98), (0.70, 0.04)]], 0.70),
    "r": ([[(0.04, 0.42), (0.04, 0.98)], arc(0.36, 0.72, 0.32, 180, 268, 16)], 0.42),
    "a": ([arc(0.28, 0.70, 0.27, 0, 360, 40), [(0.55, 0.43), (0.55, 0.98)]], 0.55),
    "p": ([arc(0.30, 0.70, 0.27, 0, 360, 40), [(0.03, 0.43), (0.03, 1.30)]], 0.57),
    "o": ([arc(0.29, 0.70, 0.28, 0, 360, 40)], 0.57),
    "!": ([[(0.13, 0.02), (0.10, 0.60)]], 0.21),
    "R": ([[(0.04, 0.04), (0.04, 0.98)], [(0.04, 0.04), (0.30, 0.04)] + arc(0.30, 0.29, 0.25, -90, 90, 20) + [(0.04, 0.54)], [(0.26, 0.54), (0.56, 0.98)]], 0.56),
    "n": ([[(0.02, 0.43), (0.02, 0.98)], arc(0.27, 0.70, 0.25, 180, 360, 20, 0.27) + [(0.52, 0.98)]], 0.52),
}
LETTERS["u"] = ([[(0.02, 0.43)] + arc(0.27, 0.71, 0.25, 180, 0, 20, 0.27), [(0.52, 0.43), (0.52, 0.98)]], 0.52)


def shifted(m, down, right):
    out = np.zeros_like(m)
    h, w = m.shape
    out[down:, right:] = m[:h - down, :w - right]
    return out


def egg(p, cx, cy, r):
    pts = []
    for k in range(64):
        a = 2 * math.pi * k / 64
        s = math.sin(a)
        rr = r * (1.0 - 0.13 * max(0.0, -s))
        pts.append((cx + math.cos(a) * rr * 0.82, cy + s * r * (1.12 if s < 0 else 0.92)))
    m = p.shape(pts, color=hexc(CREAM), outline=r * 0.18, shade=0.30, shade_radius=r * 0.8)
    for sx, sy, sr, c in ((-0.30, -0.28, 0.18, TEAL), (0.30, 0.05, 0.17, CORAL), (-0.14, 0.42, 0.14, TEAL), (0.28, -0.52, 0.11, CORAL), (-0.50, 0.12, 0.10, CORAL)):
        p.shape(ellipse_pts(cx + sx * r, cy + sy * r, sr * r, sr * r * 0.95, 24), color=hexc(c), outline=0.0, clip=m)


def draw(word, height=300):
    """The word as a picture so high (px)."""
    gap, width, em = 0.215, 0.235, 1.0
    adv = [LETTERS[c][1] for c in word]
    total = sum(adv) + gap * (len(word) - 1) + 0.02
    ppt = height / 1.78
    w = int((total + 0.55) * ppt)
    p = Piece("logo", w, height, (0.27 * ppt, 0.24 * ppt), ppt)
    x = 0.0
    todo = []
    for i, c in enumerate(word):
        strokes, a = LETTERS[c]
        up = (-0.03, 0.03, -0.03, 0.02, -0.03, 0.0)[i % 6]
        tilt = math.radians((-4, 3, -3, 3, -3, 5)[i % 6] if c != "!" else 6)
        cx, cy = x + a / 2, 0.70
        turn = lambda q: (cx + (x + q[0] - cx) * math.cos(tilt) - (q[1] - cy) * math.sin(tilt), cy + up + (x + q[0] - cx) * math.sin(tilt) + (q[1] - cy) * math.cos(tilt))
        todo.append((c, [[turn(q) for q in s] for s in strokes], turn((0.105, 0.93)) if c == "!" else None))
        x += a + gap
    ys = (np.arange(p.H, dtype=np.float32) + 0.5) / p.H
    t = np.clip((ys - 0.12) / 0.62, 0, 1)[:, None, None]
    grad = np.array(hexc(SUN), np.float32) * (1 - t) + np.array(hexc(ORANGE), np.float32) * t
    grad = np.broadcast_to(grad, (p.H, p.W, 3))
    # from the last to the first: a letter lies on the one after it
    for c, strokes, dot in reversed(todo):
        m = np.clip(np.max([p.line_mask(s, width) for s in strokes], 0), 0, 1)
        depth = int(p.units(0.065))
        edge = np.zeros_like(m)
        for k in range(1, depth + 1, max(1, depth // 10)):
            edge = np.maximum(edge, shifted(m, k, k // 3))
        p.paint(dilate(np.maximum(m, edge), p.units(0.050)), color=INK)
        p.paint(edge, color=hexc("#C2501E"))
        p.paint(m, color=grad)
        p.paint(np.clip(m - shifted(m, int(p.units(0.042)), int(p.units(0.026))), 0, 1), color=(1.0, 0.98, 0.85), alpha=0.75)
    for c, strokes, dot in todo:
        if dot:
            egg(p, dot[0], dot[1], 0.165)
    from draw import SS
    # (premultiplied while it shrinks: no light seam round it)
    pre = np.dstack([p.P, p.A])
    small = pre.reshape(p.H // SS, SS, p.W // SS, SS, 4).mean((1, 3))
    small[..., :3] /= np.maximum(small[..., 3:], 1e-4)
    return Image.fromarray((np.clip(small, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
