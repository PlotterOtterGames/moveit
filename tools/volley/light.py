"""Volejboll!'s light on the people and the ball, in one small picture (2026-12-25; how: tools/ring/light.py): a summer day on the sand. Four numbers a direction
the surface faces, as the camera sees it:
    R  how lit it is (the sun high on the left, the sky all over, the warm sand from below)
    G  a broad soft sheen
    B  what shiny things mirror: the sun small and soft, a little of the sky
    A  the edge, where a surface turns from the eye

python tools/volley/light.py [--preview]   ->  Assets/Games/Volley/Art/volley_light.png
"""
import os
import sys

import numpy as np
from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Volley", "Art")


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ball(n=128):
    ax = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(ax, -ax)
    r = np.sqrt(x * x + y * y)
    k = np.where(r > 0.995, 0.995 / np.maximum(r, 1e-6), 1)
    x, y = x * k, y * k
    z = np.sqrt(np.maximum(0, 1 - x * x - y * y))
    sun = np.array([-0.42, 0.66, 0.62])
    sun /= np.linalg.norm(sun)
    d = x * sun[0] + y * sun[1] + z * sun[2]
    lit = 0.80 * smooth(-0.32, 0.62, d) + 0.20 * smooth(-0.6, 0.9, y)
    lit += 0.22 * smooth(0.10, 0.95, -y)          # the sand throws light back up
    lit *= 0.72 + 0.28 * z ** 0.7
    sheen = np.exp(-(((x + 0.24) / 0.36) ** 2 + ((y - 0.40) / 0.46) ** 2))

    def spot(cx, cy, size, power):
        return power * np.exp(-(((x - cx) ** 2 + (y - cy) ** 2) / size ** 2) ** 1.6)
    shine = spot(-0.33, 0.52, 0.135, 1.0) + spot(-0.33, 0.52, 0.30, 0.22)
    shine += 0.10 * smooth(-0.2, 0.9, y) * smooth(1.0, 0.72, r)   # a little of the sky, no line where it ends
    edge = (1 - z) ** 2.0 * (0.50 + 0.50 * smooth(-0.8, 0.6, y))
    return np.clip(np.stack([lit, sheen, shine, edge], -1), 0, 1)


def main():
    os.makedirs(ART, exist_ok=True)
    Image.fromarray((ball() * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(ART, "volley_light.png"))
    if "--preview" in sys.argv:
        out = os.path.join(os.path.dirname(__file__), "out")
        os.makedirs(out, exist_ok=True)
        big = ball(256)
        Image.fromarray((np.concatenate([big[..., i] for i in range(4)], 1) * 255).astype(np.uint8)).save(os.path.join(out, "light.png"))


if __name__ == "__main__":
    main()
