"""Yjet!'s name (2026-12-24): Vrapo!'s stickers (tools/vrapo/logo.py: chunky rounded strokes, a plum outline, a block edge), sunny, its "!" on a star. The whole
Albanian alphabet is here, for any other word."""
import math
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "vrapo"))
import logo as vl  # noqa: E402
from draw import INK, SS, Piece, dilate, hexc  # noqa: E402

arc, shifted = vl.arc, vl.shifted
bowl = lambda x=0.28: arc(x, 0.70, 0.27, 0, 360, 40)
stem = lambda x, a=0.43, b=0.98: [(x, a), (x, b)]
dot = lambda x, y=0.14: [(x, y), (x + 0.004, y)]
# in em: x right, y down; 0 the capitals' top, 1 the baseline, small letters from 0.43
L = dict(vl.LETTERS)
L.update({
    "Y": ([[(0.0, 0.04), (0.33, 0.50), (0.66, 0.04)], [(0.33, 0.50), (0.33, 0.98)]], 0.66),
    "P": ([stem(0.04, 0.04), [(0.04, 0.04), (0.30, 0.04)] + arc(0.30, 0.31, 0.27, -90, 90, 20) + [(0.04, 0.58)]], 0.57),
    "B": ([stem(0.04, 0.04), [(0.04, 0.04), (0.28, 0.04)] + arc(0.28, 0.26, 0.22, -90, 90, 18) + [(0.04, 0.48)], [(0.28, 0.48), (0.32, 0.48)] + arc(0.32, 0.73, 0.25, -90, 90, 20) + [(0.04, 0.98)]], 0.57),
    "D": ([stem(0.04, 0.04), [(0.04, 0.04), (0.20, 0.04)] + arc(0.20, 0.51, 0.42, -90, 90, 28, 0.47) + [(0.04, 0.98)]], 0.62),
    "F": ([[(0.52, 0.04), (0.04, 0.04), (0.04, 0.98)], [(0.04, 0.50), (0.44, 0.50)]], 0.52),
    "K": ([stem(0.04, 0.04), [(0.56, 0.04), (0.06, 0.58)], [(0.22, 0.42), (0.60, 0.98)]], 0.60),
    "S": ([arc(0.29, 0.27, 0.235, -35, -270, 26) + arc(0.29, 0.745, 0.245, -90, 145, 26)], 0.56),
    "T": ([[(0.0, 0.04), (0.60, 0.04)], [(0.30, 0.04), (0.30, 0.98)]], 0.60),
    "W": ([[(0.0, 0.04), (0.22, 0.98), (0.44, 0.30), (0.66, 0.98), (0.88, 0.04)]], 0.88),
    "C": ([arc(0.38, 0.51, 0.36, -48, -312, 34, 0.47)], 0.64),
    "E": ([[(0.50, 0.04), (0.04, 0.04), (0.04, 0.98), (0.52, 0.98)], [(0.04, 0.50), (0.44, 0.50)]], 0.52),
    "b": ([stem(0.03, 0.02), bowl(0.30)], 0.57),
    "c": ([arc(0.28, 0.70, 0.26, -48, -312, 28)], 0.46),
    "e": ([[(0.04, 0.715), (0.55, 0.715)] + arc(0.29, 0.70, 0.28, 0, -298, 34, 0.30)], 0.56),
    "f": ([[(0.36, 0.07)] + arc(0.32, 0.23, 0.17, -90, -180, 10) + [(0.15, 0.98)], [(0.0, 0.46), (0.33, 0.46)]], 0.34),
    "g": ([bowl(), [(0.55, 0.43), (0.55, 1.10)] + arc(0.29, 1.08, 0.26, 0, 140, 20, 0.20)], 0.56),
    "h": ([stem(0.02, 0.02), arc(0.27, 0.70, 0.25, 180, 360, 20, 0.27) + [(0.52, 0.98)]], 0.52),
    "i": ([stem(0.06), dot(0.06)], 0.12),
    "j": ([[(0.20, 0.43), (0.20, 1.08)] + arc(0.03, 1.08, 0.17, 0, 100, 14), dot(0.20)], 0.26),
    "k": ([stem(0.03, 0.02), [(0.42, 0.43), (0.06, 0.74)], [(0.18, 0.64), (0.46, 0.98)]], 0.46),
    "l": ([stem(0.06, 0.02)], 0.12),
    "q": ([bowl(), [(0.55, 0.43), (0.55, 1.30)]], 0.56),
    "s": ([arc(0.225, 0.555, 0.165, -25, -270, 20, 0.15) + arc(0.225, 0.85, 0.165, -90, 155, 20, 0.15)], 0.42),
    "t": ([[(0.15, 0.12), (0.15, 0.80)] + arc(0.32, 0.80, 0.17, 180, 80, 12), [(0.0, 0.43), (0.34, 0.43)]], 0.36),
    "y": ([[(0.02, 0.43), (0.27, 0.95)], [(0.52, 0.43), (0.20, 1.18), (0.06, 1.26)]], 0.52),
    "z": ([[(0.02, 0.45), (0.42, 0.45), (0.02, 0.96), (0.44, 0.96)]], 0.45),
    "w": ([[(0.0, 0.43), (0.18, 0.96), (0.35, 0.52), (0.52, 0.96), (0.70, 0.43)]], 0.70),
})
L["ë"] = (L["e"][0] + [dot(0.14, 0.15), dot(0.42, 0.15)], L["e"][1])

THIN = {"e": 0.185, "ë": 0.185, "s": 0.19, "g": 0.21, "z": 0.21}      # (where the usual stroke would close the holes)

SUNNY = dict(top="#FFE66B", low="#FF9A2E", edge="#C2501E", glint=(1.0, 0.98, 0.85))



def star(p, cx, cy, r):
    pts = []
    for k in range(60):
        a = 2 * math.pi * k / 60 - math.pi / 2 + 0.16
        q = abs((k % 12) - 6) / 6         # 1 at a point, 0 between
        rr = r * (0.56 + 0.44 * q ** 1.15)
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    p.shape(pts, color=hexc("#FFF3B0"), outline=r * 0.22, shade=0.22, shade_radius=r * 0.8)


def draw(word, height=300, look=SUNNY, wobble=1.0):
    gap, width = 0.215, 0.235
    adv = [L[c][1] for c in word]
    ppt = height / 1.78
    w = int((sum(adv) + gap * (len(word) - 1) + 0.62) * ppt)
    p = Piece("logo", w, height, (0.27 * ppt, 0.24 * ppt), ppt)
    x, todo = 0.0, []
    for i, c in enumerate(word):
        strokes, a = L[c]
        up = (-0.03, 0.03, -0.03, 0.02, -0.03, 0.0)[i % 6] * wobble
        tilt = math.radians((-4, 3, -3, 3, -3, 5)[i % 6] if c != "!" else 6) * wobble
        cx, cy = x + a / 2, 0.70
        turn = lambda q: (cx + (x + q[0] - cx) * math.cos(tilt) - (q[1] - cy) * math.sin(tilt), cy + up + (x + q[0] - cx) * math.sin(tilt) + (q[1] - cy) * math.cos(tilt))
        todo.append((THIN.get(c, width), [[turn(q) for q in s] for s in strokes], turn((0.11, 0.93)) if c == "!" else None))
        x += a + gap
    ys = (np.arange(p.H, dtype=np.float32) + 0.5) / p.H
    t = np.clip((ys - 0.12) / 0.62, 0, 1)[:, None, None]
    grad = np.broadcast_to(np.array(hexc(look["top"]), np.float32) * (1 - t) + np.array(hexc(look["low"]), np.float32) * t, (p.H, p.W, 3))
    for wide, strokes, _ in reversed(todo):
        m = np.clip(np.max([p.line_mask(s, wide) for s in strokes], 0), 0, 1)
        depth = int(p.units(0.065))
        edge = np.zeros_like(m)
        for k in range(1, depth + 1, max(1, depth // 10)):
            edge = np.maximum(edge, shifted(m, k, k // 3))
        p.paint(dilate(np.maximum(m, edge), p.units(0.050)), color=INK)
        p.paint(edge, color=hexc(look["edge"]))
        p.paint(m, color=grad)
        p.paint(np.clip(m - shifted(m, int(p.units(0.042)), int(p.units(0.026))), 0, 1), color=look["glint"], alpha=0.75)
    for _, _, at in todo:
        if at:
            star(p, at[0], at[1], 0.215)
    pre = np.dstack([p.P, p.A])
    small = pre.reshape(p.H // SS, SS, p.W // SS, SS, 4).mean((1, 3))
    small[..., :3] /= np.maximum(small[..., 3:], 1e-4)
    return Image.fromarray((np.clip(small, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
