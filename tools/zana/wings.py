"""The picture on Zana's wings (2026-12-25): panes of ice between shining veins, a coloured rim with dots of light. Laid out as the wings are (art/zana/zana.py WINGS): across = round the edge, up = from the root to
the edge; the upper wing in the upper half, the lower one below.      python tools/zana/wings.py [--preview]      -> Assets/Games/Fairy/Art/zana_wings.png"""
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Fairy", "Art")
W, H, S = 1024, 256, 3
# (the same as in zana.py)
WINGS = [dict(veins=[0.09, 0.18, 0.27, 0.35, 0.44, 0.53, 0.62, 0.72, 0.84], colours=("#F4FBFF", "#7FC8FF", "#4B5CF0", "#FFFFFF", "#FFFFFF")), dict(veins=[0.10, 0.20, 0.30, 0.40, 0.50, 0.60, 0.72, 0.86], colours=("#F4FBFF", "#C6A0FF", "#7A50E6", "#FFFFFF", "#FFFFFF"))]


def ease(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def rgb(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def wing(veins, colours):
    inner, outer, rim, vein, dot = [rgb(c) for c in colours]
    u, v = np.meshgrid((np.arange(W * S) + 0.5) / (W * S), 1 - (np.arange(H * S) + 0.5) / (H * S))
    def over(c, d, k):
        return c + (d - c) * np.clip(k, 0, 1)[..., None]
    near = np.min([np.abs(u - x) for x in veins], axis=0)
    edges = np.array([0.0] + veins + [1.0])
    i = np.clip(np.searchsorted(edges, u, side="right") - 1, 0, len(edges) - 2)
    lo, hi = edges[i], edges[i + 1]
    mid = np.abs((u - lo) / (hi - lo) * 2 - 1)                                  # 0 in the middle of a pane, 1 at its veins
    c = over(np.broadcast_to(inner, (*u.shape, 3)), outer, ease((v - 0.15) / 0.75))
    a = np.full(u.shape, 0.74)
    # a second, smaller arch inside every pane, and light near its end
    top = 0.87 - 0.10 * mid ** 3
    shine = ease((v - 0.45) / 0.3) * (1 - mid ** 2) * ease((top - v) / 0.10)
    c = over(c, dot, 0.42 * shine)
    ring = ease((0.013 - np.abs(v - (0.66 - 0.12 * mid ** 2.2))) / 0.006)
    c, a = over(c, vein, 0.75 * ring), a + 0.25 * ring
    # the rim: each pane ends in a round arch before it; dots of light in it
    out = ease((v - top) / 0.012 + 0.5)
    r = over(np.broadcast_to(rim, c.shape), outer, 0.25 * (1 - ease((v - top) / 0.05)))
    k = np.hypot(mid / 0.42, (v - 0.945) / 0.020)
    r = over(r, dot, (1 - ease((k - 0.85) / 0.3)) * (hi - lo > 0.05))
    c, a = over(c, r, out), a + (0.95 - a) * out
    width = 0.0052 + 0.010 * (1 - v) ** 2
    on = ease((width - near) / 0.0022 + 0.5) * ease((0.90 - v) / 0.03)
    c, a = over(c, vein, 0.95 * on), a + (0.95 - a) * on
    a = a * (0.55 + 0.45 * ease(v / 0.25))
    q = np.concatenate([c, a[..., None]], -1)
    return q.reshape(H, S, W, S, 4).mean((1, 3))


if __name__ == "__main__":
    q = np.concatenate([wing(**w) for w in WINGS])
    im = Image.fromarray((np.clip(q, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    im.save(os.path.join(ART, "zana_wings.png"))
    if "--preview" in sys.argv:
        b = Image.new("RGBA", im.size, "#6A8F9A")
        b.alpha_composite(im)
        b.convert("RGB").save(sys.argv[-1])
    print("WINGS", im.size)
