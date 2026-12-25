"""Dueli!'s sky (2026-12-25), a small picture of numbers: long thin clouds drawn out by the wind.
    blade_sky.png  2048 x 512, round the horizon (its left edge meets its right), from the horizon up to 60 degrees:
                   R how bright the cloud is there, G how much cloud (the blue behind it is the game's)

python tools/blade/sky.py [--preview]
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Blade", "Art")
W, H = 2048, 512


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(rnd, nx, ny):
    """Soft noise that meets itself at the sides: nx by ny bumps over the picture."""
    g = rnd.random((ny + 3, nx)).astype(np.float32)
    g = np.concatenate([g, g, g], 1)
    im = cv2.resize(g, (3 * W, int(H * (ny + 3) / ny)), interpolation=cv2.INTER_CUBIC)
    return im[:H, W:2 * W]


def main():
    rnd = np.random.default_rng(11)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    up = 1 - (yy + 0.5) / H                                     # 0 the horizon .. 1
    # the streaks lean a little: every row shifted by its height
    def lean(im, k):
        return np.take_along_axis(im, ((xx + k * up * H).astype(np.int64)) % W, 1)
    big = lean(0.62 * noise(rnd, 7, 5) + 0.38 * noise(rnd, 15, 11), 0.9)
    fine = lean(0.5 * noise(rnd, 14, 40) + 0.3 * noise(rnd, 30, 84) + 0.2 * noise(rnd, 60, 150), 2.4)
    cover = smooth(0.60, 0.95, big + 0.42 * (fine - 0.5))
    cover *= smooth(0.40, 0.62, fine + 0.35 * big) * 0.85 + 0.15
    cover *= smooth(0.04, 0.22, up) * (1 - 0.9 * smooth(0.45, 0.95, up))
    # a low bank far off, where the hills end
    bank = smooth(0.42, 0.75, lean(noise(rnd, 11, 9), 0)) * np.exp(-((up - 0.13) / 0.055) ** 2) * 0.55
    cover = np.clip(np.maximum(cover * 0.92, bank), 0, 1)
    light = np.clip(0.35 + 0.9 * (fine - 0.35) + 0.45 * cover, 0, 1)
    out = np.dstack([light * 255, cover * 255, np.zeros_like(cover)]).clip(0, 255).astype(np.uint8)
    Image.fromarray(cv2.GaussianBlur(out, (0, 0), 0.8), "RGB").save(os.path.join(ART, "blade_sky.png"))
    if "--preview" in sys.argv:
        t = np.clip(up * 1.5, 0, 1)[..., None]
        blue = np.array([255, 224, 204]) * (1 - t) + np.array([95, 170, 232]) * t
        c = np.array([243, 211, 208]) * (1 - light[..., None]) + np.array([255, 253, 246]) * light[..., None]
        im = blue * (1 - cover[..., None]) + c * cover[..., None]
        os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
        Image.fromarray(im.clip(0, 255).astype(np.uint8), "RGB").save(os.path.join(HERE, "out", "sky.png"))


if __name__ == "__main__":
    main()
