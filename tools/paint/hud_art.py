"""Pikturo!'s screen as code (2026-12-24): the plain controls of Vishu! (tools/dress/hud_art.py: paper, one dark ink, one soft shadow) with one blue,
the tools and pots of paint as art/paint/things.py renders them, and the game's name in round strokes.

    motion-service-py/.venv/Scripts/python tools/paint/hud_art.py [--preview]     -> Assets/Games/Paint/Art/paint_ui.png + .json, paint_light.png
    ... --mock out.png [--room paint_room.png]                                     the whole screen laid out as the game does it, for a look before Unity
"""
import argparse
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "dress"))
from draw import Piece, blur, catmull, dilate, ellipse_pts, erode, heart_pts, hexc, star_pts  # noqa: E402

ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Paint", "Art")
THINGS = os.path.join(REPO, "art", "paint", "things")
OUT = os.path.join(HERE, "out")
WHITE = (1.0, 1.0, 1.0)
PAPER, INK, BLUE, CORAL, SUN = hexc("#FBF5EE"), hexc("#4B3A49"), hexc("#3C7DD2"), hexc("#F0654F"), hexc("#F4BC45")
W, SIZE = 1024, 128


def cell(name, w, h=None):
    h = h or w
    return Piece(name, w, h, (w / 2, h / 2), min(w, h) / 2)


def arc(cx, cy, r, a0, a1, n=24):
    return [(cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * r) for a in np.linspace(a0, a1, n)]


def rounded(hw, hh, r, n=8, cx=0.0, cy=0.0):
    pts = []
    for (x, y), a0 in (((hw - r, -hh + r), -90), ((hw - r, hh - r), 0), ((-hw + r, hh - r), 90), ((-hw + r, -hh + r), 180)):
        pts += arc(cx + x, cy + y, r, a0, a0 + 90, n)
    return pts


def soft(p, m, dy=0.05, soften=0.06, alpha=0.24):
    """The one shadow everything has: soft, a little below."""
    p.paint(blur(np.roll(m, int(p.units(dy)), 0), p.units(soften)), color=INK, alpha=alpha, under=True)


# ---------------------------------------------------------------------------------------------------- the panels

def strip():
    p = cell("strip", 120)
    m = p.mask(rounded(0.9, 0.9, 0.64, 12))
    soft(p, m)
    p.paint(m, color=PAPER)
    return p


def pill(name, colour, shade=0.24):
    """A label (nine pieces, round ends of 44 px)."""
    p = cell(name, 96)
    m = p.mask(rounded(0.9, 0.86, 0.86, 16))
    soft(p, m, alpha=shade)
    p.paint(m, color=colour)
    return p


def round_cell(name, size, r, inner=0.0):
    p = cell(name, size)
    m = p.circle_mask(0, 0, r)
    if inner:
        m = np.clip(m - p.circle_mask(0, 0, inner), 0, 1)
    p.paint(m, color=WHITE)
    return p


def shadow(name="shadow", ry=1.0):
    p = cell(name, 128)
    X, Y = p.grid()
    p.paint(np.clip((0.98 - np.hypot(X, Y / ry)) / (0.34 if ry == 1 else 0.9), 0, 1) ** 1.5, color=INK if ry == 1 else (0.24, 0.16, 0.14))
    return p


def white():
    p = cell("white", 16)
    p.paint(np.ones((p.H, p.W), np.float32), color=WHITE)
    return p


def sparkle():
    p = cell("sparkle", 96)
    p.shape(star_pts(0, 0, 0.92, 0.17, 4, rot=-math.pi / 2), color=WHITE, outline=0)
    return p


def star():
    p = cell("star", 96)
    p.paint(dilate(p.mask(star_pts(0, 0.05, 0.80, 0.52, 5)), p.units(0.07)), color=WHITE)
    return p


def bit():
    """A piece of confetti."""
    p = cell("bit", 48)
    p.paint(p.mask(rounded(0.88, 0.5, 0.3, 6)), color=WHITE)
    return p


# ---------------------------------------------------------------------------------------------------- the icons: one flat shape each, tinted

def icon(name, draw):
    p = Piece(name, SIZE, SIZE, (SIZE / 2, SIZE / 2), SIZE / 2)
    draw(p)
    return p


def i_undo(p):
    a = [(math.cos(t) * 0.52 + 0.05, math.sin(t) * 0.48 + 0.12) for t in np.linspace(-math.pi * 0.95, math.pi * 0.55, 18)]
    p.stroke(a, 0.22, color=WHITE)
    p.paint(dilate(p.mask([(a[0][0] - 0.32, a[0][1] - 0.02), (a[0][0] + 0.24, a[0][1] - 0.30), (a[0][0] + 0.18, a[0][1] + 0.28)]), p.units(0.03)), color=WHITE)


def i_clear(p):
    """A fresh sheet: a page with its corner turned, a plus on it."""
    page = p.mask([(-0.52, -0.72), (0.20, -0.72), (0.52, -0.40), (0.52, 0.72), (-0.52, 0.72)])
    page = dilate(page, p.units(0.07))
    plus = np.maximum(p.line_mask([(0, -0.14), (0, 0.50)], 0.17), p.line_mask([(-0.32, 0.18), (0.32, 0.18)], 0.17))
    p.paint(np.clip(page - plus, 0, 1), color=WHITE)


def i_pages(p):
    """An open colouring book, a flower on its page."""
    m = np.zeros((p.H, p.W), np.float32)
    for s in (-1, 1):
        m = np.maximum(m, dilate(p.mask([(0.06 * s, -0.42), (0.40 * s, -0.55), (0.76 * s, -0.46), (0.76 * s, 0.46), (0.40 * s, 0.38), (0.06 * s, 0.54)]), p.units(0.06)))
    hole = p.circle_mask(0.42, -0.04, 0.09)
    for i in range(5):
        a = 2 * math.pi * i / 5 - math.pi / 2
        hole = np.maximum(hole, p.circle_mask(0.42 + math.cos(a) * 0.155, -0.04 + math.sin(a) * 0.155, 0.085))
    for y in (-0.16, 0.04, 0.24):
        hole = np.maximum(hole, p.line_mask([(-0.60, y - 0.02), (-0.26, y + 0.02)], 0.085))
    p.paint(np.clip(m - hole, 0, 1), color=WHITE)


def i_mirror(p):
    """A butterfly round a dotted line."""
    m = np.zeros((p.H, p.W), np.float32)
    for s in (-1, 1):
        m = np.maximum(m, p.mask(catmull([(0.13 * s, -0.02), (0.34 * s, -0.60), (0.82 * s, -0.66), (0.80 * s, -0.14), (0.42 * s, 0.06)], True, 10)))
        m = np.maximum(m, p.mask(catmull([(0.13 * s, 0.06), (0.52 * s, 0.08), (0.66 * s, 0.44), (0.36 * s, 0.66), (0.16 * s, 0.38)], True, 10)))
    for y in (-0.78, -0.40, -0.02, 0.36, 0.74):
        m = np.maximum(m, p.line_mask([(0, y - 0.06), (0, y + 0.06)], 0.10))
    p.paint(m, color=WHITE)


def i_camera(p):
    body = dilate(np.maximum(p.mask([(-0.72, -0.34), (0.72, -0.34), (0.72, 0.5), (-0.72, 0.5)]), p.mask([(-0.24, -0.5), (0.24, -0.5), (0.34, -0.3), (-0.34, -0.3)])), p.units(0.11))
    p.paint(np.clip(body - np.clip(p.circle_mask(0, 0.08, 0.40) - p.circle_mask(0, 0.08, 0.24), 0, 1), 0, 1), color=WHITE)


def i_me(p):
    """Oneself with a crown painted on (the camera's picture as the paper)."""
    p.paint(p.circle_mask(0, 0.04, 0.36), color=WHITE)
    p.paint(p.mask(catmull([(-0.72, 0.86), (-0.52, 0.56), (0, 0.46), (0.52, 0.56), (0.72, 0.86)], False, 10) + [(0.72, 0.9), (-0.72, 0.9)]), color=WHITE)
    p.paint(dilate(p.mask([(-0.36, -0.44), (-0.42, -0.84), (-0.17, -0.62), (0, -0.90), (0.17, -0.62), (0.42, -0.84), (0.36, -0.44)]), p.units(0.025)), color=WHITE)


def i_paper(p):
    """The easel."""
    p.paint(dilate(p.mask([(-0.60, -0.52), (0.60, -0.52), (0.60, 0.26), (-0.60, 0.26)]), p.units(0.08)), color=WHITE)
    for a, b in (((0, -0.84), (0, -0.6)), ((-0.34, 0.3), (-0.52, 0.86)), ((0.34, 0.3), (0.52, 0.86)), ((0, 0.3), (0, 0.66))):
        p.stroke([a, b], 0.15, color=WHITE)


def i_photo(p):
    """A picture in its frame: a hill and the sun (it goes on the wall)."""
    out = dilate(p.mask([(-0.72, -0.60), (0.72, -0.60), (0.72, 0.60), (-0.72, 0.60)]), p.units(0.10))
    hole = p.mask([(-0.58, -0.46), (0.58, -0.46), (0.58, 0.46), (-0.58, 0.46)])
    inside = np.maximum(p.mask([(-0.58, 0.46), (-0.58, 0.22), (-0.22, -0.12), (0.10, 0.20), (0.28, 0.04), (0.58, 0.32), (0.58, 0.46)]), p.circle_mask(0.28, -0.20, 0.13))
    p.paint(np.clip(out - np.clip(hole - inside, 0, 1), 0, 1), color=WHITE)


def i_hand(p):
    p.paint(p.mask(catmull([(-0.42, 0.85), (-0.55, 0.25), (-0.80, -0.12), (-0.66, -0.28), (-0.42, 0.0), (-0.44, -0.66), (-0.30, -0.74), (-0.19, -0.16), (-0.13, -0.86), (0.03, -0.86), (0.06, -0.16), (0.17, -0.76),
                            (0.32, -0.71), (0.29, -0.08), (0.43, -0.50), (0.57, -0.45), (0.50, 0.22), (0.40, 0.85)], True, 4)), color=WHITE)


def i_ok(p):
    """The remote's OK, held."""
    p.paint(np.clip(p.circle_mask(0, 0, 0.88) - p.circle_mask(0, 0, 0.70), 0, 1), color=WHITE)
    o = np.clip(p.mask(ellipse_pts(-0.24, 0, 0.25, 0.30)) - p.mask(ellipse_pts(-0.24, 0, 0.12, 0.17)), 0, 1)
    k = np.maximum(p.line_mask([(0.16, -0.24), (0.16, 0.24)], 0.13), np.maximum(p.line_mask([(0.42, -0.23), (0.18, 0.02)], 0.13), p.line_mask([(0.26, -0.04), (0.43, 0.23)], 0.13)))
    p.paint(np.maximum(o, k), color=WHITE)


def i_next(p):
    p.stroke([(-0.22, -0.52), (0.30, 0.0), (-0.22, 0.52)], 0.26, color=WHITE)


ICONS = dict(undo=i_undo, clear=i_clear, pages=i_pages, mirror=i_mirror, camera=i_camera, me=i_me, paper=i_paper, photo=i_photo, hand=i_hand, ok=i_ok, next=i_next)


# ---------------------------------------------------------------------------------------------------- the name

def letters():
    """'Pikturo!' as brush strokes in the order one writes them: (points, colour: 0 blue, 1 coral, 2 sun), x right, y down, the line at 0, capitals 1
    high. The game's character writes the same strokes on the paper (paint_ui.json "name")."""
    L = []

    def add(pts, colour=0, turn=0.0, about=(0, 0), dx=0.0):
        c, s = math.cos(turn), math.sin(turn)
        L.append(([(about[0] + dx + (x - about[0]) * c - (y - about[1]) * s, about[1] + (x - about[0]) * s + (y - about[1]) * c) for x, y in pts], colour))
    c = lambda pts, closed=False: catmull(pts, closed, 10)
    t = dict(turn=-0.05, about=(0.25, -0.5))
    add([(0.02, -0.98), (0.02, -0.02)], **t)
    add(c([(0.02, -0.97), (0.34, -0.98), (0.55, -0.78), (0.42, -0.53), (0.04, -0.47)]), **t)
    t = dict(turn=0.04, about=(0.8, -0.3), dx=0.10)
    add([(0.84, -0.60), (0.84, -0.02)], **t)
    add([(0.845, -0.915), (0.850, -0.91)], 1, **t)
    t = dict(turn=-0.03, about=(1.3, -0.5), dx=0.11)
    add([(1.14, -1.03), (1.14, -0.02)], **t)
    add([(1.53, -0.60), (1.17, -0.29)], **t)
    add([(1.27, -0.36), (1.55, -0.02)], **t)
    t = dict(turn=0.05, about=(1.95, -0.5), dx=0.15)
    add(c([(1.92, -0.93), (1.92, -0.50), (1.93, -0.17), (2.02, -0.02), (2.17, -0.04)]), **t)
    add([(1.72, -0.61), (2.14, -0.61)], **t)
    t = dict(turn=-0.04, about=(2.65, -0.3), dx=0.19)
    add(c([(2.38, -0.60), (2.38, -0.25), (2.47, -0.06), (2.62, -0.01), (2.77, -0.08), (2.84, -0.25)]), **t)
    add([(2.84, -0.60), (2.84, -0.02)], **t)
    t = dict(turn=0.04, about=(3.3, -0.3), dx=0.24)
    add([(3.17, -0.60), (3.17, -0.02)], **t)
    add(c([(3.17, -0.33), (3.28, -0.54), (3.48, -0.59)]), **t)
    add([(4.13 + math.cos(a) * 0.285, -0.305 + math.sin(a) * 0.295) for a in np.linspace(-1.9, -1.9 + 2 * math.pi, 40)])
    t = dict(turn=0.10, about=(4.6, -0.5), dx=0.17)
    add([(4.60, -1.02), (4.58, -0.36)], 1, **t)
    add([(4.575, -0.035), (4.580, -0.03)], 1, **t)
    return L


def logo(name="logo", width=1024, height=336, edge=True):
    """The name: round strokes, a white edge, a soft shadow."""
    p = Piece(name, width, height, (width * 0.055, height * 0.80), height * 0.555)
    M = [np.zeros((p.H, p.W), np.float32) for _ in range(3)]
    for pts, c in letters():
        M[c] = np.maximum(M[c], p.line_mask(pts, 0.255 if len(pts) > 2 or abs(pts[0][1] - pts[1][1]) + abs(pts[0][0] - pts[1][0]) > 0.02 else 0.30))
    M = [erode(dilate(m, 3), 3) for m in M]
    if edge:
        out = dilate(np.maximum(np.maximum(M[0], M[1]), M[2]), p.units(0.085))
        soft(p, out, dy=0.05, soften=0.04, alpha=0.30)
        p.paint(out, color=WHITE)
    for m, c in zip(M, (BLUE, CORAL, SUN)):
        p.paint(m, color=c)
    return p


# ---------------------------------------------------------------------------------------------------- the rendered things

class Picture:
    def __init__(self, name, rgba):
        self.name, self.rgba = name, rgba

    def image(self):
        return self.rgba, None


def bleed(rgba):
    """Colour under the clear edge, so nothing dark creeps in when it's drawn smaller."""
    a = rgba[..., 3:4].astype(np.float32) / 255
    c = rgba[..., :3].astype(np.float32)
    acc, wgt = c * a, a.copy()
    for _ in range(4):
        acc = np.stack([blur(acc[..., i], 3.0) for i in range(3)], -1)
        wgt = blur(wgt[..., 0], 3.0)[..., None]
        fill = acc / np.maximum(wgt, 1e-4)
        c = np.where(a > 0.02, c, np.clip(fill, 0, 255))
        acc, wgt = c * np.maximum(a, (wgt > 1e-3) * 0.02), np.maximum(a, (wgt > 1e-3) * 0.02)
    out = rgba.copy()
    out[..., :3] = c.astype(np.uint8)
    return out


def thing(name, size):
    cells = []
    for part in ("", "_paint"):
        f = os.path.join(THINGS, name + part + ".png")
        if not os.path.exists(f):
            continue
        im = Image.open(f).convert("RGBA")
        k = np.asarray(im).astype(np.float32)
        if part:                                                     # as bright as the chosen colour itself where it's lit
            lit = k[..., :3].max(-1)[k[..., 3] > 200]
            k[..., :3] = np.clip(k[..., :3] * (252.0 / np.percentile(lit, 62)), 0, 255)
        k[..., :3] *= k[..., 3:4] / 255                              # (scaled down with its cover, then divided out again)
        k = np.stack([np.asarray(Image.fromarray(k[..., i]).resize((size, size), Image.LANCZOS)) for i in range(4)], -1)
        k[..., :3] = k[..., :3] / np.maximum(k[..., 3:4] / 255, 1e-3)
        cells.append(Picture("t_" + name + part, bleed(np.clip(k + 0.5, 0, 255).astype(np.uint8))))
    return cells


def cells():
    out = [strip(), pill("tag", PAPER), pill("blue", BLUE, 0.20), pill("ink", INK, 0.20), round_cell("disc", 168, 0.94), round_cell("ring", 196, 0.94, 0.855), round_cell("dot", 64, 0.92), shadow(),
           shadow("floor", 1.0001), white(), sparkle(), star(), bit(), logo()]
    out += [icon("i_" + n, f) for n, f in ICONS.items()]
    for n, s in (("brush", 192), ("rainbow", 192), ("spray", 192), ("neon", 192), ("glitter", 192), ("stamp", 192), ("eraser", 192), ("bucket", 192), ("pot", 168), ("cursor", 256)):
        out += thing(n, s)
    return out


def pack(images, width):
    rects, x, y, row = {}, 0, 0, 0
    for n, i in sorted(images.items(), key=lambda kv: (-kv[1].shape[0], kv[0])):
        h, w = i.shape[:2]
        if x + w > width:
            x, y, row = 0, y + row + 4, 0
        rects[n] = (x, y, w, h)
        x, row = x + w + 4, max(row, h)
    return rects, int(math.ceil((y + row) / 4) * 4)


def light(n=128):
    """The character's light in one small picture of a ball (as Dino's, tools/vrapo/light.py): R how lit, G a soft sheen, B what lacquer and eyes mirror (the window), A the rim."""
    s = lambda a, b, x: np.clip((x - a) / (b - a), 0, 1) ** 2 * (3 - 2 * np.clip((x - a) / (b - a), 0, 1))
    ax = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(ax, -ax)
    r = np.sqrt(x * x + y * y)
    k = np.where(r > 0.995, 0.995 / np.maximum(r, 1e-6), 1)
    x, y = x * k, y * k
    z = np.sqrt(np.maximum(0, 1 - x * x - y * y))
    d = np.array([-0.50, 0.52, 0.69])
    d /= np.linalg.norm(d)
    lam = x * d[0] + y * d[1] + z * d[2]
    lit = 0.16 + 0.66 * s(-0.45, 0.95, lam) + 0.20 * s(-0.6, 0.8, y) + 0.05 * s(0.2, 0.95, -y)
    sheen = np.exp(-(((x + 0.26) / 0.48) ** 2 + ((y - 0.42) / 0.44) ** 2))
    box = lambda cx, cy, w, h, e: s(w + e, w, np.abs(x - cx)) * s(h + e, h, np.abs(y - cy))
    shine = 0.90 * box(-0.37, 0.47, 0.085, 0.13, 0.055) + 0.10 * np.exp(-(((x + 0.37) / 0.34) ** 2 + ((y - 0.47) / 0.36) ** 2)) + 0.22 * box(0.60, 0.20, 0.035, 0.26, 0.07)
    edge = (1 - z) ** 2.4 * (0.30 + 0.70 * s(-0.4, 0.8, y + 0.45 * x))
    return (np.clip(np.stack([lit, sheen, shine, edge], -1), 0, 1) * 255 + 0.5).astype(np.uint8)


def sheet():
    images = {c.name: c.image()[0] for c in cells()}
    rects, height = pack(images, W)
    s = np.zeros((height, W, 4), np.uint8)
    for n, (x, y, w, h) in rects.items():
        s[y:y + h, x:x + w] = images[n]
    return s, rects, images


# ---------------------------------------------------------------------------------------------------- the whole screen, for a look

PALETTE = ("#FF5A4E", "#FF9F1C", "#FFC93C", "#9BE15D", "#2FA84F", "#31C6F4", "#2F6BFF", "#7B61FF", "#FF7EC8", "#8B5A2B", "#1E1E24", "#FFFFFF")


def mock(images, path, room, pal=None):
    S, cx, sy = 480.0, 960.0, 578.0
    r = Image.open(room).convert("RGBA")
    if r.height != 1080:
        r = r.resize((int(r.width * 1080 / r.height), 1080), Image.LANCZOS)
    o = (r.width - 1920) // 2
    im = r.crop((o, 0, o + 1920, 1080))

    def pic(n, cx_, cy_, w, tint=None, h=None, alpha=1.0, turn=0):
        a = images[n].astype(np.float32).copy()
        if tint is not None:
            a[..., :3] *= np.array(hexc(tint) if isinstance(tint, str) else tint)
        a[..., 3] *= alpha
        q = Image.fromarray(a.astype(np.uint8), "RGBA").resize((int(w), int(h or w * a.shape[0] / a.shape[1])), Image.LANCZOS)
        if turn:
            q = q.rotate(turn, Image.BICUBIC)
        im.alpha_composite(q, (int(cx_ - q.width / 2), int(cy_ - q.height / 2)))

    def nine(n, x0, y0, x1, y1, c):
        a = Image.fromarray(images[n], "RGBA")
        k, w, h = a.width // 2 - 2, int(x1 - x0), int(y1 - y0)
        c = int(min(c, w / 2, h / 2))
        q = Image.new("RGBA", (w, h))
        for (sx0, sx1, dx0, dx1) in ((0, k, 0, c), (k, a.width - k, c, w - c), (a.width - k, a.width, w - c, w)):
            for (ty0, ty1, dy0, dy1) in ((0, k, 0, c), (k, a.height - k, c, h - c), (a.height - k, a.height, h - c, h)):
                if dx1 > dx0 and dy1 > dy0:
                    q.paste(a.crop((sx0, ty0, sx1, ty1)).resize((dx1 - dx0, dy1 - dy0), Image.LANCZOS), (dx0, dy0))
        im.alpha_composite(q, (int(x0), int(y0)))

    f = lambda s: ImageFont.truetype("arialbd.ttf", s)
    d = lambda: ImageDraw.Draw(im)
    ink = tuple(int(v * 255) for v in INK)
    tools = ("brush", "rainbow", "spray", "neon", "glitter", "stamp", "eraser", "bucket")
    colour = PALETTE[0]
    xs = [cx - (1.27 + 0.23 * c) * S for c in (0, 1)]
    ys = [sy + (-0.10 + (k - 1.5) * 0.262) * S for k in range(4)]
    nine("strip", xs[1] - 72, ys[0] - 72, xs[0] + 72, ys[3] + 72, 44)
    for i, t in enumerate(tools):
        x, y = xs[i % 2], ys[i // 2]
        if i == 0:
            pic("disc", x, y, 112, "#DCE9FA")
            pic("ring", x, y, 118, BLUE)
        k = 112 if i == 0 else 98
        pic("t_" + t, x, y, k)
        if "t_" + t + "_paint" in images:
            pic("t_" + t + "_paint", x, y, k, colour)
    xs = [cx + (1.25 + 0.22 * c) * S for c in (0, 1)]
    ys = [sy + (-0.02 + (k - 2.5) * 0.205) * S for k in range(6)]
    nine("strip", xs[0] - 62, ys[0] - 62, xs[1] + 62, ys[5] + 62, 44)
    for i, c in enumerate(PALETTE):
        x, y = xs[i % 2], ys[i // 2]
        k = 92 if i == 0 else 84
        pic("t_pot", x, y, k)
        pic("t_pot_paint", x, y, k, c)
        if i == 0:
            pic("ring", x, y, 106, BLUE)
    acts = (("undo", "Kthe"), ("clear", "E re"), ("pages", "Ngjyros"), (None, "Madhësia"), ("mirror", "Pasqyrë"), ("me", "Mbi mua"), ("photo", "Ruaje"))
    for i, (a, label) in enumerate(acts):
        x, y = cx + (i - 3) * 0.262 * S, 72
        pic("shadow", x, y + 5, 92, alpha=0.42)
        pic("disc", x, y, 82, PAPER)
        if a:
            pic("i_" + a, x, y, 44, INK)
        else:
            pic("dot", x, y, 30, colour)
        w = d().textlength(label, f(17)) + 30
        nine("tag", x - w / 2, 116, x + w / 2, 148, 16)
        d().text((x, 131), label, ink, f(17), "mm")
    pic("logo", 170, 80, 290)
    if pal:
        q = Image.open(pal).convert("RGBA")
        q = q.resize((int(q.width * 330 / q.height), 330), Image.LANCZOS)
        pic("floor", 215, 1040, 220, alpha=0.5, h=46)
        im.alpha_composite(q, (215 - q.width // 2, 1066 - 330))
    pic("t_cursor", 1000 + 0.445 * 150, 520 - 0.445 * 150, 150)
    pic("t_cursor_paint", 1000 + 0.445 * 150, 520 - 0.445 * 150, 150, colour)
    im.convert("RGB").save(path)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--mock")
    ap.add_argument("--room", default=os.path.join(ART, "paint_room.png"))
    ap.add_argument("--pal")
    a = ap.parse_args()
    s, rects, images = sheet()
    if a.mock:
        mock(images, a.mock, a.room, a.pal)
        return
    Image.fromarray(s, "RGBA").save(os.path.join(ART, "paint_ui.png"), optimize=True)
    Image.fromarray(light(), "RGBA").save(os.path.join(ART, "paint_light.png"))
    name = [{"colour": c, "points": [round(v, 4) for p in pts for v in p]} for pts, c in letters()]
    with open(os.path.join(ART, "paint_ui.json"), "w", encoding="utf-8") as f:
        json.dump({"size": [W, s.shape[0]], "sprites": [{"name": n, "rect": list(r)} for n, r in rects.items()], "name": name}, f, indent=1)
    print(f"paint_ui: {len(rects)} pictures, {W} x {s.shape[0]}")
    if a.preview:
        os.makedirs(OUT, exist_ok=True)
        k = s[..., 3:4].astype(np.float32) / 255
        Image.fromarray((s[..., :3] * k + np.array((150, 170, 196)) * (1 - k)).astype(np.uint8)).save(os.path.join(OUT, "sheet.png"))


if __name__ == "__main__":
    main()
