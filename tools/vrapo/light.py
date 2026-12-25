"""Vrapo!'s light on Dino, in one small picture (2026-12-23; how: tools/ring/light.py): the valley's soft morning. Four numbers for every way his
skin can face, as the camera sees it:
    R  how lit it is: a soft-edged toon light from the upper left, the sky from above, a little from the meadow below
    G  a broad soft sheen on top
    B  what shiny things mirror (his eyes, the plates): the sun small and soft
    A  the rim, where he turns from the eye: the thin warm line that sets him off from the valley

python tools/vrapo/light.py [--preview]   ->  Assets/Games/Runner/Art/vrapo_light.png
"""
import os
import sys

import numpy as np
from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Runner", "Art")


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
    sun = np.array([-0.46, 0.68, 0.57])
    sun /= np.linalg.norm(sun)
    d = x * sun[0] + y * sun[1] + z * sun[2]
    lit = 0.80 * smooth(-0.22, 0.42, d) + 0.24 * smooth(-0.8, 0.5, y)
    lit += 0.12 * smooth(0.20, 0.95, -y)
    sheen = np.exp(-(((x + 0.22) / 0.42) ** 2 + ((y - 0.46) / 0.40) ** 2))
    spot = lambda cx, cy, size, power: power * np.exp(-(((x - cx) ** 2 + (y - cy) ** 2) / size ** 2) ** 1.6)
    shine = spot(-0.36, 0.52, 0.15, 1.0) + spot(-0.36, 0.52, 0.32, 0.20)
    edge = (1 - z) ** 2.2 * (0.35 + 0.65 * smooth(-0.5, 0.7, y - 0.35 * x))
    return np.clip(np.stack([lit, sheen, shine, edge], -1), 0, 1)


if __name__ == "__main__":
    os.makedirs(ART, exist_ok=True)
    Image.fromarray((ball() * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(ART, "vrapo_light.png"))
    if "--preview" in sys.argv:
        out = os.path.join(os.path.dirname(__file__), "out")
        os.makedirs(out, exist_ok=True)
        big = ball(256)
        Image.fromarray((np.concatenate([big[..., i] for i in range(4)], 1) * 255).astype(np.uint8)).save(os.path.join(out, "light.png"))
