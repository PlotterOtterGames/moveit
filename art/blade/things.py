"""What gets cut in the square (2026-12-22): each a closed body standing on y 0, about half a metre, its own colours. The game cuts
the mesh along the stroke (BladeCut.cs) and gives the cut its inside (BladeLooks.Things: colours in step with INSIDE here)."""
import math
import os
import random

from mathutils import Vector

import kit
import props as pr
from kit import Piece, k, own, times
from props import frame

O = frame((0, 0, 0), 0)


def turned(p, prof, colour, n=20, squash=1.0):
    """A closed body turned round its middle: (y, radius); its ends run to a point."""
    rows = [[(r * math.sin(2 * math.pi * j / n), y, r * math.cos(2 * math.pi * j / n) * squash) for j in range(n)] for y, r in prof]
    mid = (prof[0][0] + prof[-1][0]) / 2
    p.grid(rows, colour, around=True, out=lambda q: q - k.U((0, 0, 0)) - Vector((0, 0, max(prof[0][0], min(prof[-1][0], q.z)) if False else mid)))


def ball(y0, y1, r, n=9, pow_=2.0):
    out = []
    for i in range(n + 1):
        v = math.pi * i / n
        out.append(((y0 + y1) / 2 - math.cos(v) * (y1 - y0) / 2, max(0.0, r * math.sin(v) ** (2 / pow_))))
    return out


def melon():
    p = Piece("Cut_Melon")
    turned(p, ball(0, 0.56, 0.30, 18), lambda i, j: own("#2F8F3C" if j % 8 < 4 else "#9FD25C"), 48)
    return p.finish(sharp=70)


def pumpkin():
    p = Piece("Cut_Pumpkin")
    n = 64
    rib = lambda j: 0.90 + 0.10 * abs(math.sin(math.pi * j / 8)) ** 0.6
    rows = [[(r * rib(j) * math.sin(2 * math.pi * j / n), y, r * rib(j) * math.cos(2 * math.pi * j / n)) for j in range(n)] for y, r in ball(0, 0.40, 0.34, 14, 2.4)]
    p.grid(rows, own("#F58A24"), around=True, out=(0, 0.2, 0))
    return p.finish(sharp=70)


def cheese():
    p = Piece("Cut_Cheese")
    turned(p, [(0, 0.0), (0.0, 0.28), (0.02, 0.31), (0.20, 0.33), (0.38, 0.31), (0.40, 0.28), (0.40, 0.0)], lambda i, j: own("#F6BC3A"), 44)
    return p.finish(sharp=45)


def log():
    p = Piece("Cut_Log")
    n = 32
    bump = [1 + 0.02 * math.sin(3 * 2 * math.pi * j / n) for j in range(n)]
    rows = [[(r * bump[j] * math.sin(2 * math.pi * j / n), y, r * bump[j] * math.cos(2 * math.pi * j / n)) for j in range(n)] for y, r in ((0, 0.0), (0, 0.17), (0.02, 0.185), (0.30, 0.175), (0.60, 0.18), (0.62, 0.165), (0.62, 0.0))]
    p.grid(rows, lambda i, j: own("#F0CC94") if i in (0, 6) or i in (1, 5) else own("#8E5C32"), around=True, out=(0, 0.3, 0))
    return p.finish(sharp=50)


def candle():
    p = Piece("Cut_Candle")
    turned(p, [(0, 0.0), (0, 0.145), (0.02, 0.15), (0.14, 0.15), (0.141, 0.15), (0.28, 0.15), (0.281, 0.15), (0.42, 0.15), (0.421, 0.15), (0.60, 0.15), (0.63, 0.13), (0.62, 0.05), (0.64, 0.012), (0.70, 0.010), (0.705, 0.0)],
           lambda i, j: own("#2B2326") if i > 11 else own("#F2553F" if i in (4, 5, 8, 9) else "#FFFDF4"), 32)
    return p.finish(sharp=50)


def pencil():
    p = Piece("Cut_Pencil")
    n = 12
    hexa = lambda r, j: r if j % 2 == 0 else r * 0.90
    prof = [(0, 0.0), (0, 0.11), (0.08, 0.115), (0.081, 0.125), (0.14, 0.125), (0.141, 0.115), (0.56, 0.115), (0.57, 0.112), (0.74, 0.035), (0.741, 0.035), (0.80, 0.0)]
    cols = ["#F58AB4", "#F58AB4", "#F58AB4", "#D8DEE6", "#D8DEE6", "#FFC21E", "#FFC21E", "#F0CC94", "#F0CC94", "#2E57D9", "#2E57D9"]
    rows = [[(hexa(r, j) * math.sin(2 * math.pi * j / n), y, hexa(r, j) * math.cos(2 * math.pi * j / n)) for j in range(n)] for y, r in prof]
    p.grid(rows, lambda i, j: own(times(cols[i], 1.0 if (j // 2) % 2 or i not in (5, 6) else 0.90)), around=True, out=lambda q: Vector((q.x, q.y, (q.z - 0.4) * 0.2)))
    return p.finish(sharp=35)


def bread():
    p = Piece("Cut_Bread")
    turned(p, [(y, r) for y, r in ball(0, 0.66, 0.19, 18, 3.0)], lambda i, j: own("#F2CE8C" if i in (4, 8, 12) and 12 <= j <= 23 else "#CE8A42"), 36, 0.86)
    return p.finish(sharp=70)


def corn():
    p = Piece("Cut_Corn")
    n = 20
    prof = [(0, 0.0), (0.0, 0.05), (0.05, 0.10), (0.16, 0.14)] + [(0.20 + 0.055 * i, (0.138 if i % 2 else 0.124) * (1 - 0.0042 * i * i)) for i in range(9)] + [(0.70, 0.055), (0.72, 0.0)]
    rows = [[(r * (1 if j % 2 else 0.93) * math.sin(2 * math.pi * j / n), y, r * (1 if j % 2 else 0.93) * math.cos(2 * math.pi * j / n)) for j in range(n)] for y, r in prof]
    p.grid(rows, lambda i, j: own("#6DB544" if i < 4 else ("#FFD23C" if (i + j // 2) % 2 else "#F6BC22")), around=True, out=lambda q: Vector((q.x, q.y, 0)))
    return p.finish(sharp=60)


def cake():
    p = Piece("Cut_Cake")
    prof = [(0, 0.0), (0, 0.30), (0.17, 0.30), (0.18, 0.30), (0.19, 0.30), (0.20, 0.22), (0.201, 0.22), (0.36, 0.22), (0.37, 0.215), (0.38, 0.20), (0.385, 0.0)]
    p_cols = ["#F2C98C", "#F7B6CC", "#F7B6CC", "#FFFFFF", "#FFFFFF", "#FFFFFF", "#F7B6CC", "#F7B6CC", "#FFFFFF", "#FFFFFF", "#FFFFFF"]
    turned(p, prof, lambda i, j: own(p_cols[i]), 44)
    return p.finish(sharp=40)


def pepper():
    p = Piece("Cut_Pepper")
    n = 48
    skin = [(0, 0.0), (0.005, 0.05), (0.02, 0.10), (0.05, 0.145), (0.10, 0.178), (0.17, 0.204), (0.25, 0.220), (0.33, 0.226), (0.40, 0.216), (0.45, 0.192), (0.48, 0.155), (0.49, 0.10), (0.47, 0.045)]
    prof = skin + [(0.50, 0.035), (0.60, 0.028), (0.61, 0.0)]
    lobe = lambda j, i: 1 - 0.10 * (0.5 + 0.5 * math.cos(2 * math.pi * j / n * 4)) * (0 < i < len(skin) - 1)
    rows = [[(r * lobe(j, i) * math.sin(2 * math.pi * j / n), y, r * lobe(j, i) * math.cos(2 * math.pi * j / n)) for j in range(n)] for i, (y, r) in enumerate(prof)]
    p.grid(rows, lambda i, j: own("#E2281F" if i < len(skin) - 1 else "#3E9A3F"), around=True, out=lambda q: Vector((q.x, q.y, (q.z - 0.26) * 0.8)))
    return p.finish(sharp=60)


PIECES = [melon, pumpkin, cheese, log, candle, pencil, bread, corn, cake, pepper]


def build():
    k.clear()
    return [f() for f in PIECES]


def main(flags):
    if "--preview" in flags:
        obs = build()
        for i, o in enumerate(obs):
            o.data.materials.append(k.shine("thing", "plain" if False else "pad"))
            o.location = k.U((((i % 5) - 2) * 0.8, 0.85 * (1 - i // 5), 0))
        k.render(os.path.join(k.PREVIEWS, "things.png"), (0, 1.6, -5), (0, 0.72, 0), 20, (1280, 540), "#8FCBEA")
    if "--export" in flags:
        k.export(build(), "BladeThings.fbx")
