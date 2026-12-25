"""Zana's cover pictures finished (2026-12-25): the light over art/zana/pictures.py's renders (brand/zana/parts/poster.png, square.png): bloom, the sign she draws in the air, stars; then the name.
-> brand/zana/zana-poster.png and -named (16:9), zana-square.png and -named, zana-logo.png, zana-poses.png
motion-service-py/.venv/Scripts/python tools/zana/poster.py --tip 0.41,0.12 --tip2 0.36,0.14 [--sign vee]          (--tip: where the wand's star is in each picture; pictures.py prints it)"""
import argparse
import glob
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
MARK = os.path.join(REPO, "brand", "logo", "tundu-logo-on-dark.png")
sys.path.insert(0, HERE)
from plates import blur, rgb  # noqa: E402

COLOURS = {"dash": "#5C9BFF", "bar": "#FF6B52", "vee": "#25E0C0", "roof": "#FFB43C", "ring": "#FF7DB8", "bolt": "#A98BFF"}
# each ends where the wand is now
WAYS = {"vee": [(-0.95, -0.80), (0, 0.85), (0.95, -0.85)], "ring": [(math.sin(t) * 0.95, -math.cos(t) * 0.95) for t in np.linspace(0.35, 2 * math.pi, 60)], "bolt": [(-0.45, 1.0), (0.42, 0.02), (-0.42, 0.0), (0.45, -1.0)]}


class Light:
    def __init__(self, h, w):
        self.a = np.zeros((h, w, 3), np.float32)
        self.y, self.x = np.mgrid[0:h, 0:w].astype(np.float32)

    def glint(self, x, y, r, c, power=1.0, turn=0.0):
        """A four-pointed star of light."""
        h, w = self.a.shape[:2]
        R = int(r * 1.3) + 2
        x0, x1, y0, y1 = max(0, int(x) - R), min(w, int(x) + R), max(0, int(y) - R), min(h, int(y) + R)
        if x1 <= x0 or y1 <= y0:
            return
        dx, dy = self.x[y0:y1, x0:x1] - x, self.y[y0:y1, x0:x1] - y
        a, b = np.abs(dx * math.cos(turn) + dy * math.sin(turn)) / r, np.abs(-dx * math.sin(turn) + dy * math.cos(turn)) / r
        k = np.clip(1 - a, 0, 1) ** 2 * np.exp(-(b / (0.045 * (1.05 - np.clip(a, 0, 1)))) ** 2) + np.clip(1 - b, 0, 1) ** 2 * np.exp(-(a / (0.045 * (1.05 - np.clip(b, 0, 1)))) ** 2)
        k += 0.8 * np.exp(-((a * a + b * b) / 0.018)) + 0.22 * np.exp(-((a * a + b * b) / 0.12))
        self.a[y0:y1, x0:x1] += np.clip(k, 0, 1.6)[..., None] * np.array(c, np.float32) * power


def finish(path, sign, tip, size, round_, seed=3):
    """tip: the wand's star (0 .. 1); size: half the sign, of the picture's height; round_: the middle of the figure the stars dance about."""
    im = cv2.imread(path)[..., ::-1].astype(np.float32) / 255
    h, w = im.shape[:2]
    K = h / 900
    r = np.random.default_rng(seed)
    col = rgb(COLOURS[sign])
    L = Light(h, w)
    b = np.clip(im.max(-1, keepdims=True) - 0.80, 0, 1) / 0.20 * im
    im = 1 - (1 - im) * (1 - np.clip(blur(b, 7 * K) * 0.12 + blur(b, 28 * K) * 0.09 + blur(b, 80 * K) * 0.06, 0, 1))
    # the sign: a ribbon of light, its beginning thin, the wand's star at its end
    P = WAYS[sign]
    W = []
    for (x0, y0), (x1, y1) in zip(P, P[1:]):
        n = max(2, int(math.hypot(x1 - x0, y1 - y0) * 90))
        W += [(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n) for i in range(n)]
    W = np.array(W + [P[-1]], np.float32)
    k = 7
    pad = np.concatenate([np.repeat(W[:1], k, 0), W, np.repeat(W[-1:], k, 0)])
    W = np.stack([np.convolve(pad[:, i], np.ones(2 * k + 1) / (2 * k + 1), "valid") for i in (0, 1)], 1)
    W = (W - W[-1]) * size * h + np.array([tip[0] * w, tip[1] * h])
    core, wide = np.zeros((h, w), np.float32), np.zeros((h, w), np.float32)
    for i in range(len(W) - 1):
        t = i / (len(W) - 1)
        p, q = [tuple(int(round(v * 16)) for v in z) for z in (W[i], W[i + 1])]
        e = 0.20 + 0.80 * min(1, t * 1.5)
        cv2.line(wide, p, q, float(e), max(1, int(23 * K * e)), cv2.LINE_AA, 4)
        cv2.line(core, p, q, 1.0, max(1, int(9 * K * e)), cv2.LINE_AA, 4)
    wide = blur(wide, 2.0 * K)
    im = im * (1 - 0.92 * wide[..., None]) + col * 0.92 * wide[..., None]
    L.a += blur(wide, 16 * K)[..., None] * col * 0.95 + blur(wide, 48 * K)[..., None] * col * 0.8
    core = blur(core, 1.2 * K)[..., None]
    im = im * (1 - core) + np.array([1.0, 0.98, 0.90], np.float32) * core
    for _ in range(46):
        x, y = W[int(r.uniform(0, 1) ** 0.6 * (len(W) - 1))] + r.normal(0, 26 * K, 2)
        L.glint(x, y, r.uniform(5, 18) * K, 0.45 + 0.55 * col, r.uniform(0.5, 1.0))
    L.glint(*W[-1], 110 * K, (1.0, 0.95, 0.78), 0.85)
    L.glint(*W[-1], 60 * K, (1.0, 0.92, 0.70), 0.5, math.pi / 4)
    for _ in range(34):
        a, d = r.uniform(0, 2 * math.pi), r.uniform(0.20, 0.38) * h
        L.glint(round_[0] * w + math.cos(a) * d, round_[1] * h + math.sin(a) * d * 0.95, r.uniform(7, 26) * K, (1.0, 0.95, 0.80) if r.uniform() < 0.6 else (0.80, 0.86, 1.0), r.uniform(0.4, 0.95))
    for _ in range(70):
        L.glint(r.uniform(0, w), r.uniform(0.05, 0.85) * h, r.uniform(3, 8) * K, (1.0, 0.95, 0.72), r.uniform(0.25, 0.7))
    im = 1 - (1 - np.clip(im, 0, 1)) * (1 - np.clip(L.a, 0, 1))
    g = im.mean(-1, keepdims=True)
    im = g + (im - g) * 1.12
    im = im + 0.10 * (im - 0.5) * (1 - np.abs(2 * im - 1))
    v = 1 - 0.24 * np.clip(np.hypot((L.x - w / 2) / (w * 0.60), (L.y - h / 2) / (h * 0.68)) - 0.45, 0, 1)
    return Image.fromarray((np.clip(im * v[..., None], 0, 1) * 255 + 0.5).astype(np.uint8)).convert("RGBA")


def put(im, what, cx, cy, height):
    q = what.resize((max(1, round(what.width * height / what.height)), max(1, round(height))), Image.LANCZOS)
    edge = round(im.height * 0.045)      # (never over the picture's edge)
    im.alpha_composite(q, (min(max(edge, round(cx - q.width / 2)), max(0, im.width - edge - q.width)), max(edge // 2, round(cy - q.height / 2))))


if __name__ == "__main__":
    two = lambda s: tuple(float(v) for v in s.split(","))
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(REPO, "brand", "zana"))
    ap.add_argument("--tip", type=two)
    ap.add_argument("--tip2", type=two)
    ap.add_argument("--sign", default="vee")
    a = ap.parse_args()
    import hud
    name = hud.name(900)
    name.save(os.path.join(a.out, "zana-logo.png"), optimize=True)
    mark = Image.open(MARK).convert("RGBA")
    mark = mark.crop(mark.getbbox())
    for n, tip, size, mid, at, tall, sign_at, sign_tall in (("poster", a.tip, 0.095, (0.53, 0.40), (0.155, 0.165), 0.21, (0.075, 0.935), 0.050), ("square", a.tip2, 0.080, (0.53, 0.52), (0.50, 0.115), 0.185, (0.10, 0.955), 0.042)):
        src = os.path.join(a.out, "parts", n + ".png")
        if not tip or not os.path.exists(src):
            continue
        im = finish(src, a.sign, tip, size, mid)
        im.convert("RGB").save(os.path.join(a.out, f"zana-{n}.png"), optimize=True)
        put(im, name, at[0] * im.width, at[1] * im.height, tall * im.height)
        put(im, mark, sign_at[0] * im.width, sign_at[1] * im.height, sign_tall * im.height)
        im.convert("RGB").save(os.path.join(a.out, f"zana-{n}-named.png"), optimize=True)
        print("POSTER", n)
    poses = sorted(glob.glob(os.path.join(a.out, "zana-pose-*.png")))
    if poses:
        n = 800
        im = Image.new("RGBA", (3 * n, 2 * n))
        for i, f in enumerate(poses[:6]):
            im.alpha_composite(Image.open(f).convert("RGBA").resize((n, n), Image.LANCZOS), ((i % 3) * n, (i // 3) * n))
        im.save(os.path.join(a.out, "zana-poses.png"), optimize=True)
