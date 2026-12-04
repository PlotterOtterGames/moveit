"""Pikturo!'s art as code (2026-11-20, the stroke mode's rework): the brush strokes' textures, and the paper.

    motion-service-py/.venv/Scripts/python tools/paint/art.py [--preview]

Writes into unity/MoveItGames/Assets/Games/Paint/Art/:

    paint_strokes.png   1024 x 512, four rows of 128 px (row 0 at the bottom), each a brush stroke laid along x one
                        stroke-width tall: a head (the brush landing, 0..128 px = 1 width), a body that repeats (128..768
                        px = 5 widths, seamless), a tail (768..1024 px = 2 widths, the brush lifting). Tundu/PaintStroke
                        lays a stroke's ribbon over it like a vector "art brush" (Illustrator's, Procreate's): the head at
                        the start, the body repeated along the length, the tail at the end. White (the colour comes from
                        the stroke): RGB = the paint's shading (bristle streaks), alpha = where paint is.
                            row 0  paint   gouache from a flat round brush: bristle streaks, a rounded landing, a dry tail
                            row 1  soft    a soft band (the neon's glow, the eraser)
                            row 2  felt    a felt-tip marker: flat, ink a little darker at its edges, round ends
                            row 3  crayon  wax on paper: the paper's grain shows through
    paper.png           512 x 512, seamless: drawing paper's grain and fibres (multiplied over the sheet's colour)

--preview writes tools/paint/out/strokes.png: each row as a stroke on paper, in a few colours.
"""
import argparse
import math
import os

import sys

import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Paint", "Art")
OUT = os.path.join(HERE, "out")

ROW = 128                  # one stroke width, px
HEAD, BODY, TAIL = 1, 5, 2  # in widths (the shader's numbers: keep in step with TunduPaintStroke.shader)
W = (HEAD + BODY + TAIL) * ROW


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def blur_wrap(a, sigma_y, sigma_x=None):
    """A Gaussian blur that wraps round the edges (seamless textures)."""
    sigma_x = sigma_y if sigma_x is None else sigma_x
    h, w = a.shape
    big = np.tile(a, (3, 3)).astype(np.float32)
    k = lambda s: max(3, int(s * 3) * 2 + 1)
    big = cv2.GaussianBlur(big, (k(sigma_x), k(sigma_y)), sigmaX=sigma_x, sigmaY=sigma_y)
    return big[h:2 * h, w:2 * w].astype(np.float64)


def periodic_noise(n, period, octaves, seed, persistence=0.55):
    """1-D value noise, periodic in `period` samples (x = 0..n-1 sampled at (x - offset) mod period by the caller)."""
    rng = np.random.default_rng(seed)
    out = np.zeros(period)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = 4 * 2 ** o
        if cells > period // 2:
            break
        knots = rng.uniform(-1, 1, cells)
        x = np.arange(period) / period * cells
        i0 = np.floor(x).astype(int) % cells
        i1 = (i0 + 1) % cells
        f = x - np.floor(x)
        f = f * f * (3 - 2 * f)
        out += amp * (knots[i0] * (1 - f) + knots[i1] * f)
        total += amp
        amp *= persistence
    return out / total


def along(noise, x):
    """The body's tile repeats from x = HEAD*ROW: noise indexed so the head runs into the tile's end and the tail
    starts where the tile starts (the shader's head -> body -> tail joins are seamless)."""
    period = BODY * ROW
    return noise[((x - HEAD * ROW) % period).astype(int)]


def bristles(seed, count, x, v, softness=0.6):
    """Bristle streaks: `count` lines across the band, each brighter or darker along its length. 0..1 per pixel."""
    rng = np.random.default_rng(seed)
    out = np.zeros_like(v)
    weight = np.zeros_like(v)
    for b in range(count):
        centre = rng.uniform(0.02, 0.98)
        width = rng.uniform(0.006, 0.02)
        tone = along(periodic_noise(W, BODY * ROW, 5, seed * 100 + b), x)
        g = np.exp(-0.5 * ((v - centre) / width) ** 2)
        out += g * (0.5 + 0.5 * tone)
        weight += g
    return np.clip(out / np.maximum(weight, 1e-3) * (1 - softness) + softness * 0.5 + 0.25, 0, 1)


def row_paint():
    y, x = np.mgrid[0:ROW, 0:W].astype(np.float64)
    v = (y + 0.5) / ROW          # across the band, 0 = one edge
    xw = (x + 0.5) / ROW         # along, in widths
    period = BODY * ROW
    # the band's half width: a rounded landing, a body that breathes a little, a tail that thins as the brush lifts
    wobble_top = along(periodic_noise(W, period, 5, 11), x.astype(int)) * 0.018
    wobble_bottom = along(periodic_noise(W, period, 5, 12), x.astype(int)) * 0.018
    half = np.full_like(xw, 0.46)
    nose = np.clip(xw / 0.75, 0, 1)
    half = np.where(xw < 0.75, 0.46 * np.sqrt(np.clip(1 - (1 - nose) ** 2, 0, 1)) * 0.92 + 0.04 * nose, half)
    tail_t = np.clip((xw - (HEAD + BODY)) / TAIL, 0, 1)
    half = half * (1 - 0.55 * tail_t ** 1.4)
    top = 0.5 - half + wobble_top
    bottom = 0.5 + half + wobble_bottom
    rough = along(periodic_noise(W, period, 7, 13), x.astype(int)) * 0.008
    band = smoothstep(top - 0.012 + rough, top + 0.012 + rough, v) * (1 - smoothstep(bottom - 0.012 - rough, bottom + 0.012 - rough, v))
    streak = bristles(5, 46, x.astype(int), v, softness=0.35)
    # dry brush: near the edges, and more and more along the tail, the paint breaks into streaks
    edge = np.clip((np.abs(v - 0.5) - (half - 0.13)) / 0.13, 0, 1)
    dry = np.clip(edge * 0.75 + tail_t ** 1.2 * 1.1, 0, 1)
    gaps = smoothstep(0.25 + 0.5 * dry, 0.45 + 0.5 * dry, streak)
    alpha = band * np.where(dry > 0.01, gaps * dry + (1 - dry), 1.0)
    # the paint's shading: bristle streaks a little darker, a soft sheen along the upper third
    shade = 0.84 + 0.16 * streak
    sheen = np.exp(-0.5 * ((v - 0.32) / 0.07) ** 2) * 0.05 * (1 - tail_t)
    rgb = np.clip(shade + sheen, 0, 1)
    return rgb, alpha


def row_soft():
    y, x = np.mgrid[0:ROW, 0:W].astype(np.float64)
    v = (y + 0.5) / ROW
    xw = (x + 0.5) / ROW
    across = np.exp(-0.5 * ((v - 0.5) / 0.2) ** 2)
    ends = smoothstep(0.0, 0.8, xw) * (1 - smoothstep(HEAD + BODY + 0.2, HEAD + BODY + TAIL - 0.1, xw))
    return np.ones_like(v), across * ends


def row_felt():
    y, x = np.mgrid[0:ROW, 0:W].astype(np.float64)
    v = (y + 0.5) / ROW
    xw = (x + 0.5) / ROW
    # a round tip at each end: the band's half width follows a half disc there
    r = 0.45
    start = np.sqrt(np.clip(r * r - np.clip(r - xw, 0, r) ** 2, 0, None))
    end_x = HEAD + BODY + TAIL - 0.05
    end = np.sqrt(np.clip(r * r - np.clip(xw - (end_x - r), 0, r) ** 2, 0, None))
    half = np.minimum(start, end)
    d = np.abs(v - 0.5)
    alpha = 1 - smoothstep(half - 0.015, half + 0.015, d)
    ink = 0.86 + 0.14 * (1 - smoothstep(0.25, 0.45, d))   # the ink pools a little at the edges
    return ink, alpha * (half > 0.01)


def row_crayon():
    y, x = np.mgrid[0:ROW, 0:W].astype(np.float64)
    v = (y + 0.5) / ROW
    xw = (x + 0.5) / ROW
    rng = np.random.default_rng(31)
    period = BODY * ROW
    # paper grain: a field periodic along x (the body repeats), tall-ish grains
    g = blur_wrap(rng.uniform(0, 1, (ROW, period)), 1.2, 0.8)
    g = (g - g.min()) / (g.max() - g.min())
    grain = g[:, ((x[0] - HEAD * ROW) % period).astype(int)]
    half = 0.44 * smoothstep(0.0, 0.5, xw) * (1 - 0.4 * smoothstep(HEAD + BODY, HEAD + BODY + TAIL, xw))
    d = np.abs(v - 0.5)
    band = 1 - smoothstep(half - 0.03, half + 0.03, d)
    press = 0.55 + 0.25 * (1 - smoothstep(0.1, 0.45, d))   # pressed harder in the middle
    alpha = band * smoothstep(1 - press - 0.12, 1 - press + 0.12, grain)
    return np.full_like(v, 0.97), alpha


def paper(size=512, seed=7):
    """Drawing paper: soft mottling, fine grain, a few long fibres. Seamless. Around 1 (multiplied over a colour)."""
    rng = np.random.default_rng(seed)
    mottle = blur_wrap(rng.normal(0, 1, (size, size)), 18)
    mottle /= np.abs(mottle).max()
    grain = blur_wrap(rng.normal(0, 1, (size, size)), 0.8)
    grain /= np.abs(grain).max()
    fibres = np.zeros((size, size))
    for _ in range(140):
        x0, y0 = rng.uniform(0, size, 2)
        a = rng.uniform(0, math.pi)
        length = rng.uniform(10, 40)
        for t in np.linspace(0, 1, int(length * 2)):
            xi = int(x0 + math.cos(a) * length * t) % size
            yi = int(y0 + math.sin(a) * length * t) % size
            fibres[yi, xi] += 1
    fibres = blur_wrap(fibres, 0.6)
    fibres /= max(fibres.max(), 1e-6)
    tone = 1 - 0.035 * mottle - 0.045 * grain - 0.05 * fibres
    return np.clip(tone, 0, 1)


def save_rgba(path, rgb, alpha):
    img = np.dstack([rgb, rgb, rgb, alpha]) if rgb.ndim == 2 else np.dstack([rgb, alpha])
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)


def build_strokes():
    rows = [row_paint(), row_soft(), row_felt(), row_crayon()]
    rgb = np.zeros((4 * ROW, W))
    alpha = np.zeros((4 * ROW, W))
    for i, (r, a) in enumerate(rows):
        top = (3 - i) * ROW        # row 0 at the bottom of the image (texture v = 0)
        rgb[top:top + ROW] = r
        alpha[top:top + ROW] = a
    # colour bled under transparent pixels (white: the strokes' colour comes from the vertices)
    return rgb, alpha


def preview(rgb, alpha, paper_tone):
    """Each row as a 12-width stroke on paper, the shader's mapping: head, the body repeated, tail."""
    os.makedirs(OUT, exist_ok=True)
    colours = [(0.18, 0.42, 1.0), (1.0, 0.35, 0.3), (0.16, 0.66, 0.31), (0.48, 0.38, 1.0)]
    length = 12
    k = 0.5        # preview scale: 64 px a width
    h = int(ROW * k)
    canvas = np.ones((4 * (h + 40) + 40, int(length * ROW * k) + 80, 3)) * np.array([1.0, 0.973, 0.933])
    tile = paper_tone[: canvas.shape[0] % 512 or 512]
    py = np.arange(canvas.shape[0]) % paper_tone.shape[0]
    px = np.arange(canvas.shape[1]) % paper_tone.shape[1]
    canvas *= paper_tone[np.ix_(py, px)][..., None]
    for r in range(4):
        top = (3 - r) * ROW
        xs = np.arange(int(length * ROW * k))
        xw = xs / (ROW * k)
        u = np.where(xw < HEAD, xw * ROW,
                     np.where(xw > length - TAIL, (HEAD + BODY) * ROW + (xw - (length - TAIL)) * ROW,
                              HEAD * ROW + ((xw - HEAD) * ROW) % (BODY * ROW)))
        u = np.clip(u.astype(int), 0, W - 1)
        vs = np.clip((np.arange(h) / k).astype(int), 0, ROW - 1)
        tex_rgb = rgb[top + vs][:, u]
        tex_a = alpha[top + vs][:, u]
        y0, x0 = 40 + r * (h + 40), 40
        c = np.array(colours[r])
        region = canvas[y0:y0 + h, x0:x0 + len(xs)]
        canvas[y0:y0 + h, x0:x0 + len(xs)] = region * (1 - tex_a[..., None]) + (tex_rgb[..., None] * c) * tex_a[..., None]
    Image.fromarray((np.clip(canvas, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "strokes.png"))
    print("   ", os.path.join(OUT, "strokes.png"))


def main():
    ap = argparse.ArgumentParser(description="Pikturo!'s art as code")
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--strokes", action="store_true", help="only the strokes' texture and the paper")
    args = ap.parse_args()
    os.makedirs(ART, exist_ok=True)
    rgb, alpha = build_strokes()
    save_rgba(os.path.join(ART, "paint_strokes.png"), rgb, alpha)
    tone = paper()
    grey = (tone * 255 + 0.5).astype(np.uint8)
    Image.fromarray(np.dstack([grey, grey, grey]), "RGB").save(os.path.join(ART, "paper.png"), optimize=True)
    print("wrote paint_strokes.png and paper.png")
    if args.preview:
        preview(rgb, alpha, tone)
    if args.strokes:
        return

    import hud_art
    import json
    cells = hud_art.sheet_cells()
    images = {c.name: c.image()[0] for c in cells}
    rects, height = hud_art.pack(images, width=2048)
    sheet = np.zeros((height, 2048, 4), np.uint8)
    for name, (x, y, w, h) in rects.items():
        sheet[y:y + h, x:x + w] = images[name]
    Image.fromarray(sheet, "RGBA").save(os.path.join(ART, "paint_ui.png"), optimize=True)
    with open(os.path.join(ART, "paint_ui.json"), "w", encoding="utf-8") as f:
        json.dump({"size": [2048, height], "sprites": [{"name": n, "rect": list(r)} for n, r in sorted(rects.items())]}, f, indent=1)
    print(f"  {len(rects)} pictures -> paint_ui.png (2048 x {height})")
    Image.fromarray(hud_art.board().image()[0], "RGBA").save(os.path.join(ART, "board.png"), optimize=True)
    room = hud_art.studio()
    Image.fromarray(room, "RGB").save(os.path.join(ART, "studio.png"), optimize=True)
    print("  board.png, studio.png")
    if args.preview:
        os.makedirs(OUT, exist_ok=True)
        a = sheet[..., 3:4].astype(np.float32) / 255
        bg = np.zeros((height, 2048, 3), np.float32) + np.array(hud_art.hexc("#5B6B8C"), np.float32) * 255
        Image.fromarray((sheet[..., :3] * a + bg * (1 - a)).astype(np.uint8)).save(os.path.join(OUT, "sheet.png"))
        print("   ", os.path.join(OUT, "sheet.png"))


if __name__ == "__main__":
    main()
