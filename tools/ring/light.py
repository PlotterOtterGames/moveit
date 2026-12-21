"""Boks!'s light, in one small picture (2026-12-17, after Wii Sports Boxing: docs/wii-boxing.md "How it looks").

Nothing in the ring is lit by a light: every shiny thing looks up this ball by which way its surface faces the camera, one
texture read a pixel, as Nintendo's do. Four numbers a direction:
    R  how lit it is (from above and in front, darker where it turns away)
    G  a broad soft sheen (skin, hair, cloth)
    B  the arena: the big lamp, the smaller ones round it, the bright canvas from below (gloves, pads, ropes)
    A  the edge, where a surface turns from the eye (the see-through boxer)

python tools/ring/light.py [--preview]   ->  Assets/Games/Ring/Art/ring_light.png
"""
import os, sys
import numpy as np
from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Ring", "Art")
N = 128


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ball(n=N):
    ax = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(ax, -ax)
    r = np.sqrt(x * x + y * y)
    k = np.where(r > 0.995, 0.995 / np.maximum(r, 1e-6), 1)  # outside the ball: its edge, so that nothing bleeds in
    x, y = x * k, y * k
    z = np.sqrt(np.maximum(0, 1 - x * x - y * y))
    light = np.array([-0.10, 0.74, 0.66])
    light /= np.linalg.norm(light)
    d = x * light[0] + y * light[1] + z * light[2]
    lit = smooth(-0.40, 1.02, d) * (0.30 + 0.70 * z ** 0.9)
    lit = lit + 0.10 * smooth(0.25, 0.95, -y)  # the canvas lights it from below
    sheen = np.exp(-((x / 0.30) ** 2 + ((y - 0.42) / 0.50) ** 2))

    def lamp(cx, cy, size, power):
        return power * np.exp(-(((x - cx) ** 2 + (y - cy) ** 2) / size ** 2) ** 1.3)
    arena = lamp(0, 0.60, 0.21, 1.0) + lamp(-0.56, 0.42, 0.11, 0.34) + lamp(0.56, 0.42, 0.11, 0.34)
    arena += 0.16 * np.exp(-((x / 0.42) ** 2 + ((y - 0.50) / 0.34) ** 2))  # (their glow)
    arena += 0.15 * smooth(-0.22, -0.62, y) * (1 - 0.6 * smooth(-0.62, -0.98, y))
    edge = (1 - z) ** 2.2 * (0.45 + 0.55 * smooth(-0.9, 0.7, y))
    return np.clip(np.stack([lit, sheen, arena, edge], -1), 0, 1)


def main():
    os.makedirs(ART, exist_ok=True)
    b = ball()
    Image.fromarray((b * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(ART, "ring_light.png"))
    if "--preview" in sys.argv:
        out = os.path.join(os.path.dirname(__file__), "out")
        os.makedirs(out, exist_ok=True)
        big = ball(256)
        Image.fromarray((np.concatenate([big[..., i] for i in range(4)], 1) * 255).astype(np.uint8)).save(os.path.join(out, "light.png"))


if __name__ == "__main__":
    main()
