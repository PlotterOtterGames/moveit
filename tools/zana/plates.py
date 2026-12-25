"""python tools/zana/plates.py [--from dir] [--to dir] [hours]     the rendered wood (art/zana/run.sh --garden) as the game's pictures zana_garden_<hour>.png and zana_front_<hour>.png: the lamps' glow, the sun's
or the moon's beams through the leaves, a little more life in the colours, quieter corners."""
import argparse
import os

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
IN = os.path.join(HERE, "..", "..", "art", "zana", "out")
OUT = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Fairy", "Art")
rgb = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)], np.float32)
# beams: from where (of the picture's width and height), their angles, colour, strength; the glow: from which brightness, how much; colour, contrast
HOURS = {
    "dusk": dict(at=(0.02, -0.35), beams=((0.60, 0.030, 0.9), (0.72, 0.045, 1.0), (0.86, 0.028, 0.7), (1.00, 0.040, 0.8)), light="#FFC87A", much=0.105, glow=(0.90, 0.75), colour=1.14, contrast=0.12),
    "night": dict(at=(0.50, 0.24), beams=((0.70, 0.050, 0.8), (1.05, 0.060, 1.0), (1.45, 0.045, 0.8), (1.85, 0.060, 1.0), (2.30, 0.050, 0.8)), light="#CDE4FF", much=0.060, glow=(0.72, 1.25), colour=1.16, contrast=0.10),
    "dawn": dict(at=(0.02, -0.35), beams=((0.62, 0.030, 0.9), (0.74, 0.045, 1.0), (0.88, 0.028, 0.7), (1.00, 0.040, 0.8)), light="#FFF0C0", much=0.085, glow=(0.93, 0.60), colour=1.16, contrast=0.13),
}


def blur(a, s):
    h, w = a.shape[:2]
    f = 4 if s > 12 else 1
    b = cv2.resize(a, (w // f, h // f), interpolation=cv2.INTER_AREA) if f > 1 else a
    b = cv2.GaussianBlur(b, (0, 0), s / f)
    return cv2.resize(b, (w, h), interpolation=cv2.INTER_LINEAR) if f > 1 else b


def grade(im, h, grey=None):
    g = im.mean(-1, keepdims=True)
    im = g + (im - g) * h["colour"]
    return im + h["contrast"] * (im - 0.5) * (1 - np.abs(2 * im - 1))


def back(path, name):
    h = HOURS[name]
    im = cv2.imread(path)[..., ::-1].astype(np.float32) / 255
    H, W = im.shape[:2]
    K = W / 2240
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    dx, dy = x - h["at"][0] * W, y - h["at"][1] * H
    a, r = np.arctan2(dy, dx), np.hypot(dx, dy) / H
    beam = sum(np.exp(-((a - m) / s) ** 2) * p for m, s, p in h["beams"])
    fade = np.clip(1.45 - r * 0.62, 0, 1) if name != "night" else np.clip((r - 0.10) / 0.25, 0, 1) * np.clip(1.25 - r * 1.15, 0, 1)
    im = 1 - (1 - im) * (1 - (beam * fade)[..., None] * rgb(h["light"]) * h["much"] * 1.6)
    lo, much = h["glow"]
    b = np.clip(im.max(-1, keepdims=True) - lo, 0, 1) / (1 - lo) * im
    halo = blur(b, 7 * K) * 0.16 + blur(b, 26 * K) * 0.17 + blur(b, 70 * K) * 0.15
    im = 1 - (1 - np.clip(im, 0, 1)) * (1 - np.clip(halo * much, 0, 1))
    im = grade(im, h)
    v = 1 - 0.17 * np.clip(np.hypot((x - W / 2) / (W * 0.58), (y - H / 2) / (H * 0.70)) - 0.45, 0, 1)
    return np.clip(im * v[..., None], 0, 1)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("hours", nargs="*", default=list(HOURS))
    ap.add_argument("--from", dest="src", default=IN)
    ap.add_argument("--to", default=OUT)
    a = ap.parse_args()
    for n in a.hours:
        q = os.path.join(a.src, f"garden_{n}.png")
        if os.path.exists(q):
            cv2.imwrite(os.path.join(a.to, f"zana_garden_{n}.png"), (back(q, n)[..., ::-1] * 255 + 0.5).astype(np.uint8))
        q = os.path.join(a.src, f"garden_{n}_front.png")
        if os.path.exists(q):
            im = cv2.imread(q, cv2.IMREAD_UNCHANGED).astype(np.float32) / 255
            c = np.clip(grade(im[..., 2::-1], HOURS[n]) * 0.94, 0, 1)
            m = im[..., 3:]
            # (the colour goes on under the edge: no dark seam where the game blends it)
            pre, w = blur(c * m, 6), blur(np.repeat(m, 3, 2), 6)
            c = np.where(m > 0.9, c, np.where(w > 1e-3, pre / np.maximum(w, 1e-3) * (1 - m) + c * m, 0.4))
            cv2.imwrite(os.path.join(a.to, f"zana_front_{n}.png"), (np.clip(np.concatenate([c[..., ::-1], m], -1), 0, 1) * 255 + 0.5).astype(np.uint8))
        print("PLATES", n)
