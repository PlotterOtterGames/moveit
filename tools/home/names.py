"""Every game's name as the home screen shows it: the games' own lettering out of their sheets, and three made here (Iks!, Tenis!, Lunapark!) that had none on a sheet.
    python tools/home/names.py     -> tools/home/out/names.png (all nine, for a look); names() is used by hud.py"""
import json
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "ring"))
import hud as rh  # noqa: E402

GAMES = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games")
S = 4
rgb = lambda h: np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32)


def letter(ch, size, weight=900, soft=0.032):
    """One letter's mask with rounded corners, large; and its origin in it."""
    f = ImageFont.truetype(rh.FONT, size)
    f.set_variation_by_axes([32, weight])
    l, t, r, b = f.getbbox(ch, anchor="ls")
    pad = int(size * 0.4)
    im = Image.new("L", (r - l + 2 * pad, b - t + 2 * pad), 0)
    ImageDraw.Draw(im).text((pad - l, pad - t), ch, font=f, fill=255, anchor="ls")
    m = (np.asarray(im) > 127).astype(np.uint8)
    k = size * soft
    d = lambda q: cv2.distanceTransform(q, cv2.DIST_L2, cv2.DIST_MASK_PRECISE)
    core = (d(m) > k).astype(np.uint8)
    m = (d(1 - core) <= k).astype(np.uint8)
    return m, pad - l, pad - t, f


def grown(m, r):
    """The mask r wider, soft over a pixel."""
    d = cv2.distanceTransform((m < 0.5).astype(np.uint8), cv2.DIST_L2, cv2.DIST_MASK_PRECISE)
    return np.clip(r - d + 0.5, 0, 1).astype(np.float32)


class Name:
    def __init__(self, w, h):
        self.im = np.zeros((h * S, w * S, 4), np.float32)      # colours weighed by how much they show

    def lay(self, m, colour, a=1.0):
        """colour: one, or a picture as large as the mask."""
        m = (m * a)[..., None]
        c = np.asarray(colour, np.float32)
        c = np.broadcast_to(c, self.im[..., :3].shape)
        self.im[..., :3] = self.im[..., :3] * (1 - m) + c * m
        self.im[..., 3:] = self.im[..., 3:] * (1 - m) + 255 * m

    def done(self):
        h, w = self.im.shape[0] // S, self.im.shape[1] // S
        q = self.im.reshape(h, S, w, S, 4).mean((1, 3))
        a = np.maximum(q[..., 3:], 1e-3)
        im = Image.fromarray(np.concatenate([q[..., :3] * 255 / a, q[..., 3:]], -1).clip(0, 255).astype(np.uint8), "RGBA")
        return im.crop(im.getbbox())


def sticker(word, size, top, low, rim, under, wide=0.060, deep=0.045, step=None, apart=0.0, lose=(), marks=None):
    """Heavy letters with a rim, a little depth under them. step(i, n): (up, degrees) of a letter; lose: marks' dots that something else takes the place of (letters' numbers)."""
    px = size * S
    pad = int(size * 0.55)
    probe = letter("o", px)[3]
    adv = [0.0]
    for a, b in zip(word, word[1:]):
        adv.append(adv[-1] + probe.getlength(a + b) - probe.getlength(b) + apart * px)
    total = adv[-1] + probe.getlength(word[-1])
    W, H = int(total / S + 2 * pad), int(size * 1.35 + 2 * pad)
    n = Name(W, H)
    full = np.zeros((H * S, W * S), np.float32)
    base = int((pad + size * 0.95) * S)
    dots = {}
    for i, ch in enumerate(word):
        m, ox, oy, _ = letter(ch, px)
        if i in lose:      # the dot: its lowest or highest separate piece
            k, lab, box, mid = cv2.connectedComponentsWithStats(m)
            j = max(range(1, k), key=lambda q: mid[q][1]) if ch == "!" else min(range(1, k), key=lambda q: mid[q][1])
            dots[i] = (mid[j][0] - ox, mid[j][1] - oy, box[j][2])
            m = np.where(lab == j, 0, m).astype(np.uint8)
        up, turn = step(i, len(word)) if step else (0, 0)
        cx = pad * S + adv[i] + probe.getlength(ch) / 2
        M = cv2.getRotationMatrix2D((ox + probe.getlength(ch) / 2, oy), turn, 1.0)
        M[0, 2] += cx - ox - probe.getlength(ch) / 2
        M[1, 2] += base - up * px - oy
        full = np.maximum(full, cv2.warpAffine(m.astype(np.float32), M, (W * S, H * S), flags=cv2.INTER_LINEAR))
        if i in dots:
            x, y, w = dots[i]
            p = M @ np.array([x + ox, y + oy, 1.0])
            dots[i] = (p[0], p[1], w)
    marked = np.zeros_like(full)
    for x, y, w in dots.values():
        cv2.circle(marked, (int(x), int(y)), int(w * (marks[1] if marks else 0.6)), 1.0, -1, cv2.LINE_AA)
    r = wide * px
    edge = grown(np.maximum(full, marked), r)
    d = int(deep * px)
    low_ = np.maximum.reduce([np.roll(edge, k, 0) for k in range(0, d + 1, max(1, d // 24))])
    shade = cv2.GaussianBlur(np.roll(low_, int(0.03 * px), 0), (0, 0), 0.045 * px)
    n.lay(np.clip(shade * 0.30, 0, 1), rgb("#1B1A38"))
    n.lay(low_, rgb(under))
    n.lay(edge, rgb(rim))
    y = np.linspace(0, 1, H * S)[:, None, None]
    t = np.clip((y * H * S - (base - 0.73 * px)) / (0.73 * px), 0, 1)
    n.lay(full, rgb(top) * (1 - t) + rgb(low) * t)
    if marks:
        for i, (x, y, w) in dots.items():
            marks[0](n, x, y, w * marks[1])
    return n.done()


def tennis_ball(n, x, y, r):
    h, w = n.im.shape[:2]
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = (X - x) / r, (Y - y) / r
    d = np.hypot(u, v)
    m = np.clip((1 - d) * r + 0.5, 0, 1)
    k = np.clip(0.62 - 0.34 * u * 0.5 - 0.55 * v, 0, 1)[..., None]
    n.lay(m, rgb("#B5D92B") * (1 - k) + rgb("#E9FA5C") * k)
    for s in (-1, 1):      # its seams
        e = np.abs(np.hypot(u - s * 1.12, v - s * 0.35) - 0.92)
        n.lay(m * np.clip((0.085 - e) * r + 0.5, 0, 1), rgb("#FFFFFF"))


def little_x(n, x, y, r):
    h, w = n.im.shape[:2]
    m = np.zeros((h, w), np.float32)
    q = r * 0.62
    for s in (-1, 1):
        cv2.line(m, (int(x - q), int(y - s * q)), (int(x + q), int(y + s * q)), 1.0, int(r * 0.62), cv2.LINE_AA)
    n.lay(m, rgb("#F0382E"))


def balloon(n, x, y, r):
    h, w = n.im.shape[:2]
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
    y = y - r * 0.05
    u, v = (X - x) / r, (Y - y) / (r * 1.12)
    d = np.hypot(u * (1 + 0.16 * np.clip(v, 0, 1)), v)
    m = np.clip((1 - d) * r + 0.5, 0, 1)
    k = np.clip(0.55 - 0.35 * u - 0.45 * v, 0, 1)[..., None]
    n.lay(m, rgb("#E8402F") * (1 - k) + rgb("#FF7A62") * k)
    g = np.clip((1 - np.hypot((u + 0.36) / 0.20, (v + 0.42) / 0.26)) * r * 0.2 + 0.5, 0, 1)
    n.lay(g, rgb("#FFFFFF"), 0.85)


def cut(game, file, box):
    x, y, w, h = box
    im = Image.open(os.path.join(GAMES, game, "Art", file)).convert("RGBA").crop((x, y, x + w, y + h))
    return im.crop(im.getbbox())


def listed(game, file, *keys):
    j = json.load(open(os.path.join(GAMES, game, "Art", file + ".json")))
    d = j.get("sprites") or j["rects"]
    if isinstance(d, list):
        d = {q["name"]: q["rect"] for q in d}
    k = next(k for k in keys if k in d)
    v = d[k]
    return cut(game, file + ".png", [v[a] for a in ("x", "y", "w", "h")] if isinstance(v, dict) else v)


def whole(im, colour, rim):
    """Lettering whose white edge was cut off by its own sheet's border: the edge drawn anew round the letters."""
    im = Image.fromarray(cv2.copyMakeBorder(np.asarray(im), 6, 6, rim + 4, 6, cv2.BORDER_CONSTANT, value=(255, 255, 255, 0)), "RGBA")
    a = np.asarray(im).astype(np.float32)
    ink = np.clip(1 - (np.abs(a[..., :3] - rgb(colour)).max(-1) - 20) / 60, 0, 1) * a[..., 3] / 255
    big = cv2.resize(ink, None, fx=4, fy=4, interpolation=cv2.INTER_CUBIC)
    edge = cv2.resize(grown((big > 0.5).astype(np.uint8), rim * 4), (a.shape[1], a.shape[0]), interpolation=cv2.INTER_AREA)
    left = np.zeros_like(edge)
    left[:, :int(a.shape[1] * 0.10)] = 1      # only where it was cut
    e = (edge * left)[..., None]
    al = np.maximum(a[..., 3:] / 255, e)
    c = np.where(ink[..., None] > 0, a[..., :3], 255.0)
    k = np.where(left[..., None] > 0, c * ink[..., None] + 255 * (1 - ink[..., None]), a[..., :3])
    im = Image.fromarray(np.concatenate([k, al * 255], -1).clip(0, 255).astype(np.uint8), "RGBA")
    return im.crop(im.getbbox())


def names():
    wave = lambda i, n: (0.10 * math.sin(i / (n - 1) * math.tau * 1.05 + 0.2), 9 * math.cos(i / (n - 1) * math.tau * 1.05 + 0.2))
    return {
        "vrapo": cut("Runner", "vrapo_ui.png", (0, 0, 761, 292)),
        "vishu": whole(listed("Dress", "dress_ui", "logo", "title", "name"), "#D4607E", 12),
        "pikturo": listed("Paint", "paint_ui", "logo", "title", "name"),
        "iks": sticker("Iks!", 214, "#FF6552", "#E32A22", "#FFFFFF", "#D3DEE6", 0.052, 0.022, lambda i, n: (0, (-4, 3, -3, 5)[i]), 0.022, (3,), (little_x, 0.72)),
        "boks": cut("Ring", "boks_ui.png", (0, 0, 776, 310)),
        "tenis": sticker("Tenis!", 200, "#FFFFFF", "#F1FBEA", "#1E8B4F", "#12613A", 0.062, 0.045, None, 0.016, (3, 5), (tennis_ball, 0.64)),
        "dueli": cut("Blade", "blade_ui.png", (612, 0, 738, 230)),
        "volejboll": cut("Volley", "volley_ui.png", (0, 306, 856, 204)),
        "lunapark": sticker("Lunapark!", 176, "#FFE05A", "#FFB32B", "#3B5BDB", "#27399B", 0.064, 0.050, wave, 0.022, (8,), (balloon, 0.72)),
    }


if __name__ == "__main__":
    os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
    W = Image.new("RGB", (1900, 640), (126, 190, 150))
    x = y = 20
    for k, im in names().items():
        im = im.resize((int(im.width * 160 / im.height), 160), Image.LANCZOS)
        if x + im.width > 1890:
            x, y = 20, y + 200
        W.paste(im, (x, y), im)
        x += im.width + 40
    W.save(os.path.join(HERE, "out", "names.png"))
