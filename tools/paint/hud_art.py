"""Pikturo!'s studio as code (2026-11-20): the HUD's pictures and the room around the paper, in the house style
(tools/dress/draw.py: smooth shapes 4x supersampled, soft pillow shading, plum outlines) and the brand's palette.

Used by tools/paint/art.py (it writes the files): see there. Units in a cell are half its size (cell(): -1..1), y down.
White or light-grey parts are tinted by the game (the paint's colour: a brush's bristles, the paint dollops, a badge).
"""
import importlib.util
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "dress"))
from draw import INK, Piece, catmull, dilate, ellipse_pts, heart_pts, hexc, rotate, star_pts  # noqa: E402

_spec = importlib.util.spec_from_file_location("space_art", os.path.join(REPO, "tools", "space", "art.py"))
space_art = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(space_art)
cell, pack, capsule_pts = space_art.cell, space_art.pack, space_art.capsule_pts

WHITE = (1.0, 1.0, 1.0)
WOOD, WOOD_DARK, WOOD_LIGHT, WOOD_DEEP = hexc("#E2A566"), hexc("#B87638"), hexc("#F5CF94"), hexc("#8A5426")
SUN, CORAL, SKY, GRAPE, LEAF, PINK = hexc("#FFC93C"), hexc("#FF5A4E"), hexc("#31C6F4"), hexc("#7B61FF"), hexc("#7CCB4E"), hexc("#FF7EC8")
METAL, METAL_DARK = hexc("#D9DEE8"), hexc("#9AA3B5")
CREAM = hexc("#FFF6E6")


def arc(cx, cy, r, a0, a1, n=24, ry=None):
    ry = ry if ry is not None else r
    return [(cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * ry) for a in np.linspace(a0, a1, n)]


def rounded(hw, hh, r, n=8, cx=0.0, cy=0.0):
    pts = []
    for (x, y), a0 in (((hw - r, -hh + r), -90), ((hw - r, hh - r), 0), ((-hw + r, hh - r), 90), ((-hw + r, -hh + r), 180)):
        pts += arc(cx + x, cy + y, r, a0, a0 + 90, n)
    return pts


def grain(p, mask, colour, amount=0.06, scale=9.0, seed=1, angle=0.0):
    """Wood grain over a mask: soft streaks along the board (darker lines on the colour)."""
    xs, ys = p.grid()
    c, s = math.cos(angle), math.sin(angle)
    u, v = xs * c + ys * s, -xs * s + ys * c
    rng = np.random.default_rng(seed)
    ph = rng.uniform(0, 6.28, 3)
    wave = np.sin(v * scale * 3.1 + 1.6 * np.sin(u * 2.3 + ph[0]) + ph[1]) * 0.5 + 0.5
    wave = wave ** 6 + 0.35 * (np.sin(v * scale * 9.7 + 0.8 * np.sin(u * 5.1 + ph[2])) * 0.5 + 0.5) ** 8
    shade = np.clip(1 - amount * wave, 0, 1)[..., None] * np.asarray(colour, np.float32)
    p.paint(mask * 0.85, color=shade)


# ---------------------------------------------------------------------------------------------------- furniture

def tray():
    """The tool caddy (nine pieces): a wooden tray, its rim raised, its floor a step down."""
    p = cell("tray", 256)
    outer = p.shape(rounded(0.97, 0.97, 0.42), color=WOOD, outline=0.03, shade=0.35, shade_radius=0.12)
    grain(p, outer, WOOD, 0.07, seed=3)
    floor = p.mask(rounded(0.8, 0.8, 0.3))
    p.paint(dilate(floor, p.units(0.025)), color=WOOD_DEEP, alpha=0.6)
    p.fill(floor, color=WOOD_DARK, outline=0.0, shade=-0.25, shade_radius=0.1)
    grain(p, floor, WOOD_DARK, 0.08, seed=4)
    return p


def slot():
    """A tool's place in the tray: a little dip (shaded inside from the top left)."""
    p = cell("slot", 128)
    m = p.mask(rounded(0.94, 0.94, 0.34))
    p.fill(m, color=hexc("#9C6131"), outline=0.0, shade=-0.45, shade_radius=0.2)
    return p


def rail():
    """The shelf the buttons stand on (nine pieces)."""
    p = Piece("rail", 256, 112, (128, 56), 56)
    m = p.shape(rounded(2.25, 0.86, 0.42), color=WOOD, outline=0.05, shade=0.4, shade_radius=0.25)
    grain(p, m, WOOD, 0.08, scale=6, seed=5)
    lip = p.mask(rounded(2.15, 0.12, 0.1, cy=0.62))
    p.paint(lip, color=WOOD_LIGHT, alpha=0.5)
    return p


def board():
    """The drawing board the paper lies on (its own texture, nine pieces of 64 px): plywood, a rounded edge."""
    p = cell("board", 256)
    m = p.shape(rounded(0.98, 0.98, 0.32), color=hexc("#D99A5B"), outline=0.025, shade=0.3, shade_radius=0.14)
    grain(p, m, hexc("#D99A5B"), 0.09, scale=5, seed=7)
    inner = p.mask(rounded(0.84, 0.84, 0.2))
    p.paint(inner, color=hexc("#CB8C4E"), alpha=0.5)
    return p


def palette():
    """An artist's palette, standing up: a long bean of wood with a thumb hole near the bottom."""
    p = Piece("palette", 320, 760, (160, 380), 160)
    outline = catmull([(x, -y) for x, y in [(0.0, -2.32), (0.62, -2.18), (0.9, -1.6), (0.92, -0.6), (0.94, 0.6), (0.9, 1.6),
                                             (0.7, 2.2), (0.2, 2.36), (-0.35, 2.3), (-0.82, 1.95), (-0.95, 1.2), (-0.75, 0.75),
                                             (-0.88, 0.2), (-0.92, -0.9), (-0.88, -1.7), (-0.6, -2.2)]], True, 12)
    m = p.shape(outline, color=WOOD, outline=0.035, shade=0.35, shade_radius=0.18)
    grain(p, m, WOOD, 0.08, scale=4, seed=9, angle=1.45)
    hole = p.mask(ellipse_pts(-0.42, -1.72, 0.22, 0.3, 40))
    p.paint(dilate(hole, p.units(0.035)), color=INK)
    p.A *= (1 - hole)
    p.P *= (1 - hole)[..., None]
    # old paint dried round the edge (a palette that is used)
    rng = np.random.default_rng(12)
    for colour in (CORAL, SKY, SUN, LEAF, GRAPE, PINK):
        for _ in range(2):
            x, y = rng.uniform(-0.7, 0.75), rng.uniform(-2.1, 2.1)
            if (x + 0.42) ** 2 / 0.12 + (y + 1.72) ** 2 / 0.2 < 1.4:
                continue
            blob = catmull([(x + math.cos(a) * r, y + math.sin(a) * r * 0.8)
                            for a, r in zip(np.linspace(0, 6.28, 7, endpoint=False), rng.uniform(0.04, 0.09, 7))], True, 6)
            p.paint(p.mask(blob) * m, color=colour, alpha=0.55)
    return p


def blob():
    """A dollop of paint on the palette (white: the HUD tints it): a soft heap with a little peak, darker underneath."""
    p = cell("blob", 128)
    rng = np.random.default_rng(21)
    pts = [(math.cos(a) * r, math.sin(a) * r * 0.88 + 0.06) for a, r in
           zip(np.linspace(0, 6.28, 9, endpoint=False), 0.82 + rng.uniform(-0.07, 0.07, 9))]
    m = p.shape(catmull(pts, True, 10), color=(0.82, 0.82, 0.82), outline=0.05, ink=(0.3, 0.3, 0.3), shade=0.45, shade_radius=0.3)
    # the heap's inner swirl, a little lighter
    swirl = p.mask(catmull([(-0.3, -0.05), (0.05, -0.32), (0.38, -0.12), (0.2, 0.22), (-0.15, 0.25)], True, 8))
    p.paint(swirl * m, color=(0.95, 0.95, 0.95), alpha=0.6)
    return p


def blob_shine():
    p = cell("blob_shine", 128)
    p.paint(p.mask(ellipse_pts(-0.32, -0.38, 0.2, 0.12, 24)), color=WHITE, alpha=0.95)
    p.paint(p.mask(ellipse_pts(0.1, -0.5, 0.07, 0.05, 16)), color=WHITE, alpha=0.8)
    return p


def badge():
    """A round button (white enamel: the HUD tints it), bevelled."""
    p = cell("badge", 128)
    p.shape(ellipse_pts(0, 0, 0.94, 0.94, 64), color=(0.9, 0.9, 0.9), outline=0.06, ink=(0.32, 0.32, 0.32), shade=0.45,
            shade_radius=0.25)
    inner = p.mask(ellipse_pts(0, 0, 0.74, 0.74, 64))
    p.paint(inner, color=WHITE)
    return p


def card():
    """A paper card (nine pieces), a soft shadow under it."""
    p = cell("card", 192)
    shadow = p.mask(rounded(0.9, 0.9, 0.2, cx=0.04, cy=0.06))
    from draw import blur
    p.paint(blur(shadow, p.units(0.05)), color=(0.0, 0.0, 0.0), alpha=0.35)
    p.shape(rounded(0.88, 0.88, 0.16), color=CREAM, outline=0.0)
    return p


def tag():
    """A wooden tag (nine pieces): the way to paint, bottom left."""
    p = cell("tag", 192)
    m = p.shape(rounded(0.95, 0.92, 0.3), color=WOOD, outline=0.03, shade=0.3, shade_radius=0.15)
    grain(p, m, WOOD, 0.07, seed=17)
    return p


def tape():
    """A strip of masking tape, its ends torn."""
    p = Piece("tape", 192, 64, (96, 32), 32)
    rng = np.random.default_rng(31)
    top = [(x, -0.62 + rng.uniform(-0.04, 0.04)) for x in np.linspace(-2.6, 2.6, 14)]
    right = [(2.75 + rng.uniform(-0.12, 0.12), y) for y in np.linspace(-0.62, 0.62, 6)]
    bottom = [(x, 0.62 + rng.uniform(-0.04, 0.04)) for x in np.linspace(2.6, -2.6, 14)]
    left = [(-2.75 + rng.uniform(-0.12, 0.12), y) for y in np.linspace(0.62, -0.62, 6)]
    p.shape(top + right + bottom + left, color=hexc("#F1E3B8"), outline=0.0, alpha=0.92)
    return p


def clip():
    """A binder clip holding the paper to the board (its jaw over the paper's edge)."""
    p = Piece("clip", 128, 160, (64, 80), 64)
    p.stroke(arc(0, -0.75, 0.42, 200, 340, 16), 0.09, color=METAL_DARK)
    p.stroke(arc(0, -0.75, 0.42, 200, 340, 16), 0.05, color=METAL)
    p.shape(rounded(0.72, 0.62, 0.16, cy=0.32), color=hexc("#2B2F45"), outline=0.04, shade=0.45, shade_radius=0.2)
    p.paint(p.mask(rounded(0.55, 0.08, 0.06, cy=-0.08)), color=hexc("#5A6185"), alpha=0.9)
    return p


# ---------------------------------------------------------------------------------------------------- the tools

def brush_parts(name, tip_colour=None, rainbow=False, handle=hexc("#F2B33D"), length=1.0):
    """A paintbrush lying from the bottom left to the top right: a lacquered handle, a silver ferrule, bristles.
    Returns (picture, its bristles' tint mask picture or None)."""
    p = cell(name, 160)
    t = cell(name + "_tint", 160)
    ang = math.radians(-40)

    def along(x, y):   # x along the brush (tip at +), y across
        return (x * math.cos(ang) - y * math.sin(ang), x * math.sin(ang) + y * math.cos(ang))

    def shape(pts):
        return [along(x, y) for x, y in pts]
    hl = catmull([(-1.25, 0.0), (-1.2, -0.1), (-0.5, -0.085), (0.0, -0.075), (0.0, 0.075), (-0.5, 0.085), (-1.2, 0.1)], True, 6)
    p.shape(shape(hl), color=handle, outline=0.045, shade=0.45, shade_radius=0.06)
    p.shape(shape(rounded(0.16, 0.1, 0.04, cx=0.12)), color=METAL, outline=0.045, shade=0.5, shade_radius=0.05)
    p.stroke(shape([(0.04, -0.09), (0.04, 0.09)]), 0.02, color=METAL_DARK)
    bristles = catmull([(0.27, -0.11), (0.6, -0.14), (0.86, -0.06), (0.98, 0.0), (0.86, 0.06), (0.6, 0.14), (0.27, 0.11)], True, 8)
    if rainbow:
        m = p.shape(shape(bristles), color=WHITE, outline=0.045)
        bands = [CORAL, hexc("#FF9F1C"), SUN, LEAF, SKY, GRAPE]
        xs, ys = p.grid()
        across = (-(xs * math.sin(ang)) + ys * math.cos(ang))
        k = np.clip(((across + 0.14) / 0.28 * len(bands)).astype(int), 0, len(bands) - 1)
        col = np.array(bands, np.float32)[k]
        p.paint(m, color=col)
        p.shade_inside(m, 0.0)
        return p, None
    p.shape(shape(bristles), color=hexc("#F3E7D3"), outline=0.045)
    wet = catmull([(0.5, -0.15), (0.62, -0.15), (0.86, -0.07), (1.0, 0.0), (0.86, 0.07), (0.62, 0.15), (0.5, 0.15),
                   (0.44, 0.06), (0.47, -0.04)], True, 8)
    wm = t.mask(shape(wet)) * t.mask(shape(bristles))
    t.fill(wm, color=(0.86, 0.86, 0.86), outline=0.0, shade=0.45, shade_radius=0.06)
    t.paint(t.mask(shape(catmull([(0.62, -0.08), (0.84, -0.03), (0.72, -0.01)], True, 5))), color=WHITE, alpha=0.9)
    return p, t


def tool_spray():
    p = cell("tool_spray", 160)
    t = cell("tool_spray_tint", 160)
    body = rounded(0.36, 0.6, 0.1, cy=0.28)
    t.fill(t.mask(body), color=(0.88, 0.88, 0.88), outline=0.0, shade=0.5, shade_radius=0.18)
    bm = p.mask(body)
    p.paint(np.clip(dilate(bm, p.units(0.045)) - bm, 0, 1), color=INK)
    t.paint(t.mask(rounded(0.05, 0.42, 0.04, cx=-0.2, cy=0.26)), color=WHITE, alpha=0.8)   # a shine down the can
    p.shape(rounded(0.33, 0.12, 0.08, cy=-0.38), color=METAL, outline=0.045, shade=0.4, shade_radius=0.08)
    p.shape(rounded(0.12, 0.1, 0.04, cy=-0.56), color=hexc("#2B2F45"), outline=0.04)
    for k, (x, y, r) in enumerate([(0.32, -0.66, 0.05), (0.5, -0.74, 0.04), (0.44, -0.58, 0.035), (0.66, -0.68, 0.03),
                                   (0.58, -0.86, 0.03), (0.72, -0.52, 0.025)]):
        t.paint(t.mask(ellipse_pts(x, y, r, r, 12)), color=WHITE)
    return p, t


def tool_neon():
    p = cell("tool_neon", 160)
    t = cell("tool_neon_tint", 160)
    from draw import blur
    ang = math.radians(-40)

    def along(pts):
        return [(x * math.cos(ang) - y * math.sin(ang) - 0.12, x * math.sin(ang) + y * math.cos(ang) + 0.1) for x, y in pts]
    glow = t.mask(along(rounded(0.36, 0.24, 0.22, cx=0.6)))
    t.paint(blur(glow, t.units(0.16)), color=WHITE, alpha=0.75)
    p.shape(along(rounded(0.72, 0.13, 0.1, cx=-0.35)), color=hexc("#2B2F45"), outline=0.045, shade=0.3, shade_radius=0.05)
    p.shape(along(rounded(0.12, 0.15, 0.04, cx=0.42)), color=METAL, outline=0.045)
    tip = t.mask(along(catmull([(0.52, -0.1), (0.8, -0.06), (0.92, 0.0), (0.8, 0.06), (0.52, 0.1)], True, 6)))
    t.paint(dilate(tip, t.units(0.04)), color=(0.55, 0.55, 0.55))
    t.paint(tip, color=WHITE)
    p.paint(p.mask(along(rounded(0.3, 0.03, 0.02, cx=-0.4, cy=-0.04))), color=hexc("#5A6185"))
    return p, t


def tool_glitter():
    p = cell("tool_glitter", 160)
    t = cell("tool_glitter_tint", 160)
    jar = rounded(0.5, 0.56, 0.18, cy=0.28)
    fill = rounded(0.46, 0.38, 0.14, cy=0.45)
    t.fill(t.mask(fill), color=(0.85, 0.85, 0.85), outline=0.0, shade=0.35, shade_radius=0.15)
    rng = np.random.default_rng(41)
    for _ in range(26):
        x, y = rng.uniform(-0.38, 0.38), rng.uniform(0.15, 0.78)
        t.paint(t.mask(star_pts(x, y, rng.uniform(0.03, 0.06), inner=0.4, points=4)), color=WHITE)
    glass = p.mask(jar)
    p.paint(np.clip(dilate(glass, p.units(0.045)) - glass, 0, 1), color=INK)
    p.paint(glass, color=hexc("#DDF3FF"), alpha=0.22)
    p.paint(p.mask(rounded(0.06, 0.4, 0.05, cx=-0.34, cy=0.25)), color=WHITE, alpha=0.7)
    p.shape(rounded(0.42, 0.14, 0.06, cy=-0.38), color=GRAPE, outline=0.045, shade=0.4, shade_radius=0.08)
    for k in range(5):
        p.paint(p.mask(ellipse_pts(-0.24 + k * 0.12, -0.42, 0.025, 0.025, 8)), color=WHITE, alpha=0.8)
    for x, y, r in ((0.58, -0.7, 0.12), (0.76, -0.4, 0.08), (0.36, -0.82, 0.07)):
        p.paint(p.mask(star_pts(x, y, r, inner=0.3, points=4)), color=hexc("#FFF2A8"))
    return p, t


def tool_stamp():
    p = cell("tool_stamp", 160)
    p.shape(ellipse_pts(0, -0.58, 0.28, 0.26, 40), color=CORAL, outline=0.045, shade=0.5, shade_radius=0.12)
    p.shape(rounded(0.1, 0.24, 0.06, cy=-0.24), color=WOOD, outline=0.045, shade=0.3, shade_radius=0.05)
    m = p.shape(rounded(0.62, 0.2, 0.08, cy=0.1), color=WOOD, outline=0.045, shade=0.4, shade_radius=0.1)
    grain(p, m, WOOD, 0.08, seed=43)
    p.shape(rounded(0.56, 0.08, 0.03, cy=0.36), color=hexc("#3B3F55"), outline=0.04)
    return p


def tool_eraser():
    p = cell("tool_eraser", 160)
    ang = math.radians(-30)
    def tilt(pts):
        return rotate(pts, ang)
    p.shape(tilt(rounded(0.55, 0.3, 0.1, cx=0.18)), color=hexc("#FF9EB4"), outline=0.045, shade=0.45, shade_radius=0.12)
    p.shape(tilt(rounded(0.42, 0.33, 0.04, cx=-0.32)), color=hexc("#4DA3FF"), outline=0.045, shade=0.3, shade_radius=0.08)
    p.paint(p.mask(tilt(rounded(0.3, 0.05, 0.03, cx=-0.32, cy=-0.12))), color=WHITE, alpha=0.6)
    for k in range(4):
        x, y = rotate([(0.86 + 0.1 * k, 0.32 + 0.07 * (k % 2))], ang)[0]
        p.paint(p.mask(ellipse_pts(x, y, 0.04, 0.03, 10)), color=hexc("#FFC2D0"))
    return p


def tool_bucket():
    p = cell("tool_bucket", 160)
    t = cell("tool_bucket_tint", 160)
    body = [(-0.52, -0.28), (0.52, -0.28), (0.42, 0.72), (-0.42, 0.72)]
    p.stroke(arc(0, -0.3, 0.56, 190, 350, 20), 0.07, color=METAL_DARK)
    p.shape(body, color=METAL, outline=0.045, shade=0.45, shade_radius=0.18)
    p.paint(p.mask(rounded(0.5, 0.05, 0.03, cy=0.2)), color=METAL_DARK, alpha=0.6)
    paint = catmull([(-0.5, -0.32), (-0.25, -0.38), (0.0, -0.33), (0.25, -0.38), (0.5, -0.32), (0.5, -0.2), (0.32, -0.2),
                     (0.3, 0.1), (0.22, 0.16), (0.16, 0.08), (0.14, -0.2), (-0.5, -0.2)], True, 6)
    t.fill(t.mask(paint), color=(0.86, 0.86, 0.86), outline=0.0, shade=0.4, shade_radius=0.06)
    t.paint(dilate(t.mask(paint), t.units(0.035)) * (1 - t.mask(paint)), color=(0.5, 0.5, 0.5))
    p.paint(p.mask(ellipse_pts(0, -0.27, 0.5, 0.1, 30)), color=hexc("#3B3F55"), alpha=0.5)
    return p, t


# ---------------------------------------------------------------------------------------------------- icons (96 px)

def icon(name):
    return cell("icon_" + name, 96)


def icon_undo():
    p = icon("undo")
    p.stroke(arc(0.08, 0.1, 0.5, 200, 400, 30), 0.17, color=INK)
    p.stroke(arc(0.08, 0.1, 0.5, 200, 400, 30), 0.1, color=CORAL)
    p.shape([(-0.72, -0.18), (-0.18, -0.36), (-0.62, 0.22)], color=CORAL, outline=0.05)
    return p


def icon_clear():
    """A wet sponge wiping: a fresh sheet."""
    p = icon("clear")
    p.shape(rotate(rounded(0.62, 0.38, 0.14), -0.25), color=hexc("#FFD447"), outline=0.06, shade=0.4, shade_radius=0.12)
    rng = np.random.default_rng(51)
    for _ in range(9):
        x, y = rng.uniform(-0.45, 0.45), rng.uniform(-0.2, 0.2)
        p.paint(p.mask(ellipse_pts(x, y, 0.05, 0.04, 10)), color=hexc("#D9A400"), alpha=0.8)
    for x, y, r in ((0.55, -0.62, 0.16), (0.78, -0.3, 0.1), (0.3, -0.82, 0.09)):
        p.shape(ellipse_pts(x, y, r, r, 20), color=hexc("#DDF6FF"), outline=0.04)
        p.paint(p.mask(ellipse_pts(x - r * 0.35, y - r * 0.35, r * 0.25, r * 0.25, 8)), color=WHITE)
    return p


def icon_pages():
    """A colouring book, open: a flower outline on one page, coloured in on the other."""
    p = icon("pages")
    p.shape([(-0.86, -0.5), (0.0, -0.36), (0.0, 0.66), (-0.86, 0.52)], color=WHITE, outline=0.06)
    p.shape([(0.86, -0.5), (0.0, -0.36), (0.0, 0.66), (0.86, 0.52)], color=WHITE, outline=0.06)
    for k in range(5):
        a = k * 2 * math.pi / 5
        ring_pts = ellipse_pts(-0.43 + math.cos(a) * 0.17, 0.06 + math.sin(a) * 0.17, 0.11, 0.11, 14)
        p.stroke(ring_pts + ring_pts[:1], 0.03, color=INK)
        p.shape(ellipse_pts(0.43 + math.cos(a) * 0.17, 0.06 + math.sin(a) * 0.17, 0.11, 0.11, 14), color=PINK, outline=0.03)
    p.shape(ellipse_pts(0.43, 0.06, 0.08, 0.08, 12), color=SUN, outline=0.03)
    return p


def icon_size():
    p = icon("size")
    for x, r in ((-0.6, 0.12), (-0.18, 0.2), (0.42, 0.32)):
        p.shape(ellipse_pts(x, 0.12, r, r, 24), color=hexc("#3B3F55"), outline=0.0)
    return p


def icon_mirror():
    """A butterfly: what is painted on one side appears on the other."""
    p = icon("mirror")
    for s in (-1, 1):
        p.shape([(s * x, y) for x, y in catmull([(0.04, -0.2), (0.4, -0.72), (0.8, -0.5), (0.62, -0.05), (0.04, 0.05)], True, 8)],
                color=SKY if s < 0 else SKY, outline=0.05)
        p.shape([(s * x, y) for x, y in catmull([(0.04, 0.08), (0.5, 0.1), (0.62, 0.48), (0.3, 0.62), (0.04, 0.3)], True, 8)],
                color=PINK, outline=0.05)
        p.paint(p.mask(ellipse_pts(s * 0.42, -0.4, 0.1, 0.1, 12)), color=WHITE, alpha=0.85)
    p.shape(rounded(0.06, 0.5, 0.05, cy=0.08), color=hexc("#3B3F55"), outline=0.0)
    for y in (-0.86, -0.68):
        p.paint(p.mask(rounded(0.03, 0.06, 0.02, cy=y)), color=hexc("#3B3F55"))
    return p


def icon_camera():
    p = icon("camera")
    p.shape(rounded(0.82, 0.52, 0.14, cy=0.12), color=SKY, outline=0.06, shade=0.35, shade_radius=0.12)
    p.shape(rounded(0.24, 0.12, 0.05, cx=-0.3, cy=-0.42), color=SKY, outline=0.05)
    p.shape(ellipse_pts(0.0, 0.14, 0.34, 0.34, 32), color=hexc("#2B2F45"), outline=0.05)
    p.paint(p.mask(ellipse_pts(-0.1, 0.04, 0.1, 0.1, 12)), color=WHITE, alpha=0.8)
    p.paint(p.mask(ellipse_pts(0.6, -0.16, 0.07, 0.07, 10)), color=SUN)
    return p


def icon_paper():
    p = icon("paper")
    p.shape([(-0.62, -0.78), (0.32, -0.78), (0.62, -0.48), (0.62, 0.78), (-0.62, 0.78)], color=WHITE, outline=0.06)
    p.shape([(0.32, -0.78), (0.32, -0.48), (0.62, -0.48)], color=hexc("#E3E6EF"), outline=0.04)
    p.stroke(catmull([(-0.38, 0.4), (-0.15, 0.0), (0.1, 0.32), (0.36, -0.1)], False, 8), 0.1, color=CORAL)
    return p


def icon_photo():
    """A polaroid with a little sunny picture in it."""
    p = icon("photo")
    p.shape(rotate(rounded(0.7, 0.82, 0.06), 0.12), color=WHITE, outline=0.06, shade=0.2, shade_radius=0.1)
    pic = rotate(rounded(0.56, 0.5, 0.03, cy=-0.18), 0.12)
    p.shape(pic, color=hexc("#9ED8EA"), outline=0.0)
    pm = p.mask(pic)
    p.paint(p.mask(rotate(ellipse_pts(0.0, 0.55, 0.9, 0.42, 24), 0.12)) * pm, color=LEAF)
    p.paint(p.mask(rotate(ellipse_pts(0.24, -0.4, 0.13, 0.13, 16), 0.12)) * pm, color=SUN)
    return p


def icon_hand():
    p = icon("hand")
    palm = catmull([(-0.42, 0.75), (-0.5, 0.15), (-0.62, -0.2), (-0.48, -0.26), (-0.32, -0.02), (-0.3, -0.6), (-0.16, -0.66),
                    (-0.08, -0.2), (-0.04, -0.78), (0.1, -0.8), (0.14, -0.22), (0.22, -0.66), (0.36, -0.62), (0.34, -0.1),
                    (0.44, -0.4), (0.58, -0.36), (0.5, 0.2), (0.36, 0.75)], True, 6)
    p.shape(palm, color=hexc("#FFD2B0"), outline=0.06, shade=0.25, shade_radius=0.12)
    return p


def icon_way(name):
    """The ways to paint: a brush making one clean curl (brush strokes), a pencil's wiggle (free), two hands."""
    p = icon("way_" + name)
    if name == "strokes":
        p.stroke(catmull([(-0.8, 0.5), (-0.4, -0.1), (0.1, 0.2), (0.4, -0.4)], False, 10), 0.16, color=CORAL)
        p.shape(rotate(rounded(0.2, 0.09, 0.08, cx=0.62), -0.85), color=SUN, outline=0.04)
        p.shape(rotate(rounded(0.1, 0.07, 0.03, cx=0.4), -0.85), color=METAL, outline=0.04)
    elif name == "free":
        pts = [(-0.8 + 1.5 * k / 30, 0.25 * math.sin(k * 0.9) + 0.08 * math.sin(k * 2.7) + 0.2) for k in range(31)]
        p.stroke(pts, 0.09, color=SKY)
        p.shape(rotate([(0.0, -0.08), (0.62, -0.08), (0.62, 0.08), (0.0, 0.08)], -0.8, 0.0, 0.0), color=SUN, outline=0.04)
    else:
        for s in (-1, 1):
            p.shape([(s * 0.42 + x * 0.55, y * 0.8) for x, y in
                     catmull([(0.0, 0.6), (-0.3, 0.0), (-0.32, -0.55), (0.0, -0.7), (0.3, -0.55), (0.3, 0.0)], True, 6)],
                    color=hexc("#FFD2B0"), outline=0.05)
    return p


# ---------------------------------------------------------------------------------------------------- pointer, bits

def cursor():
    """The hand's pointer on the paper: a little paintbrush, its tip at the bottom left (the point it paints)."""
    p = cell("cursor", 128)
    t = cell("cursor_tint", 128)
    def place(pts):
        # x along the brush from the tip (0) toward the handle, y across; the tip at (-0.85, 0.85)
        c, s = math.cos(math.radians(-45)), math.sin(math.radians(-45))
        return [(-0.86 + x * c - y * s, 0.86 + x * s + y * c) for x, y in pts]
    handle = catmull([(0.6, -0.1), (1.6, -0.13), (2.3, -0.1), (2.36, 0.0), (2.3, 0.1), (1.6, 0.13), (0.6, 0.1)], True, 6)
    p.shape(place(handle), color=hexc("#F2B33D"), outline=0.06, shade=0.4, shade_radius=0.05)
    p.shape(place(rounded(0.2, 0.12, 0.05, cx=0.5)), color=METAL, outline=0.06, shade=0.4, shade_radius=0.05)
    tip = catmull([(0.32, -0.14), (0.12, -0.1), (0.0, 0.0), (0.12, 0.1), (0.32, 0.14)], True, 8)
    p.paint(dilate(p.mask(place(tip)), p.units(0.06)), color=INK)
    t.fill(t.mask(place(tip)), color=(0.9, 0.9, 0.9), outline=0.0, shade=0.4, shade_radius=0.05)
    return p, t


def bits():
    out = []
    d = cell("dot", 48)
    d.shape(ellipse_pts(0, 0, 0.94, 0.94, 32), color=WHITE, outline=0.0)
    out.append(d)
    r = cell("ring", 128)
    r.paint(np.clip(r.mask(ellipse_pts(0, 0, 0.96, 0.96, 64)) - r.mask(ellipse_pts(0, 0, 0.8, 0.8, 64)), 0, 1), color=WHITE)
    out.append(r)
    s = cell("star", 64)
    s.shape(star_pts(0, 0.05, 0.95, inner=0.45), color=WHITE, outline=0.0)
    out.append(s)
    k = cell("sparkle", 64)
    k.shape(star_pts(0, 0, 0.96, inner=0.22, points=4), color=WHITE, outline=0.0)
    out.append(k)
    g = cell("glow", 128)
    xs, ys = g.grid()
    rr = np.sqrt(xs * xs + ys * ys)
    g.paint(np.clip(1 - rr, 0, 1) ** 2, color=WHITE)
    out.append(g)
    c = Piece("capsule", 128, 48, (64, 24), 24)
    c.shape(capsule_pts(2.55, 0.94), color=WHITE, outline=0.0)
    out.append(c)
    pn = cell("panel", 128)
    pn.shape(rounded(0.97, 0.97, 0.5), color=WHITE, outline=0.0)
    out.append(pn)
    h = cell("heart", 64)
    h.shape(heart_pts(0, 0.02, 0.92), color=WHITE, outline=0.0)
    out.append(h)
    return out


def ribbon():
    """The banner for "Bravo!": a sunny ribbon with folded ends."""
    p = Piece("ribbon", 640, 200, (320, 100), 100)
    for s in (-1, 1):
        p.shape([(s * 2.25, -0.32), (s * 3.15, -0.32), (s * 2.85, 0.12), (s * 3.15, 0.56), (s * 2.25, 0.56)],
                color=hexc("#E89F12"), outline=0.05, shade=0.25, shade_radius=0.1)
        p.shape([(s * 2.25, 0.56), (s * 2.55, 0.32), (s * 2.55, 0.56)], color=hexc("#B37400"), outline=0.04)
    body = catmull([(-2.6, -0.6), (0.0, -0.78), (2.6, -0.6), (2.6, 0.32), (0.0, 0.14), (-2.6, 0.32)], True, 10, sharp=(0, 2, 3, 5))
    p.shape(body, color=SUN, outline=0.06, shade=0.35, shade_radius=0.15)
    return p


def kid():
    """The how-to's little painter, in parts the HUD puts together (its arms move): head with hair, smock."""
    out = []
    h = cell("kid_head", 128)
    h.shape(ellipse_pts(0, 0.08, 0.72, 0.7, 48), color=hexc("#FFD2B0"), outline=0.07, shade=0.25, shade_radius=0.2)
    hair = catmull([(-0.78, 0.05), (-0.7, -0.5), (-0.2, -0.82), (0.4, -0.78), (0.78, -0.4), (0.76, 0.0), (0.5, -0.32),
                    (0.0, -0.36), (-0.4, -0.22)], True, 8)
    h.shape(hair, color=hexc("#6B3E26"), outline=0.07, shade=0.3, shade_radius=0.15)
    for x in (-0.24, 0.24):
        h.paint(h.mask(ellipse_pts(x, 0.12, 0.07, 0.1, 12)), color=hexc("#2B1E2E"))
        h.paint(h.mask(ellipse_pts(x - 0.02, 0.08, 0.025, 0.03, 8)), color=WHITE)
        h.paint(h.mask(ellipse_pts(x * 1.6, 0.34, 0.1, 0.06, 12)), color=hexc("#FF9EAA"), alpha=0.7)
    h.stroke(arc(0, 0.3, 0.16, 20, 160, 12), 0.05, color=hexc("#2B1E2E"))
    out.append(h)
    b = Piece("kid_body", 128, 160, (64, 80), 64)
    b.shape(catmull([(-0.42, -0.95), (0.42, -0.95), (0.62, 0.0), (0.7, 1.05), (-0.7, 1.05), (-0.62, 0.0)], True, 8,
                    sharp=(3, 4)), color=SKY, outline=0.07, shade=0.3, shade_radius=0.2)
    for x, y, c in ((-0.25, 0.3, CORAL), (0.22, 0.62, SUN), (0.3, -0.1, LEAF)):
        b.paint(b.mask(ellipse_pts(x, y, 0.1, 0.08, 12)), color=c, alpha=0.9)
    out.append(b)
    return out


# ---------------------------------------------------------------------------------------------------- the room

def studio(width=1920, height=1080, seed=5):
    """The room round the paper (paper mode): a sky-blue wall in the morning sun, paint splats, the children's own
    paintings hung on strings in the top corners, a table along the bottom with crayons and a jar of brushes."""
    k = 2   # supersampled
    W, H = width * k, height * k
    rng = np.random.default_rng(seed)
    ys, xs = np.mgrid[0:height, 0:width].astype(np.float32)
    top, bottom = np.array(hexc("#A9DEF0")), np.array(hexc("#7FC3DE"))
    wall = top + (bottom - top) * (ys / height)[..., None]
    sun = np.exp(-(((xs - 160) / 900) ** 2 + ((ys + 120) / 620) ** 2))[..., None]
    wall = wall * (1 - 0.22 * sun) + np.array(hexc("#FFF3D2")) * 0.22 * sun
    # soft stripes of light from the window
    beam = np.clip(np.sin((xs * 0.8 + ys * 0.55) / 70.0) * 0.5 + 0.5, 0, 1) ** 6 * np.exp(-((xs + ys * 0.7 - 300) / 700) ** 2)
    wall += beam[..., None] * 0.05
    img = Image.fromarray((np.clip(wall, 0, 1) * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)
    d = ImageDraw.Draw(img, "RGBA")

    def splat(cx, cy, r, colour, alpha):
        pts = []
        for a in np.linspace(0, 2 * math.pi, 22, endpoint=False):
            rr = r * (0.75 + rng.uniform(0, 0.5))
            pts.append(((cx + math.cos(a) * rr) * k, (cy + math.sin(a) * rr) * k))
        d.polygon(pts, fill=tuple(int(c * 255) for c in colour) + (alpha,))
        for _ in range(5):
            a, dist = rng.uniform(0, 6.28), r * rng.uniform(1.3, 2.1)
            rr = r * rng.uniform(0.08, 0.2)
            x, y = cx + math.cos(a) * dist, cy + math.sin(a) * dist
            d.ellipse(((x - rr) * k, (y - rr) * k, (x + rr) * k, (y + rr) * k), fill=tuple(int(c * 255) for c in colour) + (alpha,))
    colours = [SUN, CORAL, LEAF, GRAPE, PINK, WHITE]
    for _ in range(26):
        x = rng.choice([rng.uniform(10, 380), rng.uniform(1540, 1910)])
        y = rng.uniform(170, 990)
        splat(x, y, rng.uniform(8, 26), colours[rng.integers(len(colours))], 70)

    # strings of paintings in the top corners
    def bunting(x0, y0, x1, y1, n, sag):
        pts = [((x0 + (x1 - x0) * t) * k, (y0 + (y1 - y0) * t + sag * math.sin(math.pi * t)) * k) for t in np.linspace(0, 1, 40)]
        d.line(pts, fill=(250, 250, 250, 230), width=3 * k)
        for i in range(n):
            t = (i + 0.7) / (n + 0.4)
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t + sag * math.sin(math.pi * t)
            tilt = (t - 0.5) * 0.25
            wpic, hpic = 74, 92
            corners = [(-wpic / 2, 6), (wpic / 2, 6), (wpic / 2, 6 + hpic), (-wpic / 2, 6 + hpic)]
            rot = [((x + cx * math.cos(tilt) - cy * math.sin(tilt)) * k, (y + cx * math.sin(tilt) + cy * math.cos(tilt)) * k)
                   for cx, cy in corners]
            shadow = [(px + 5 * k, py + 7 * k) for px, py in rot]
            d.polygon(shadow, fill=(30, 60, 90, 50))
            d.polygon(rot, fill=(255, 251, 242, 255))
            # a little picture on it
            def at(u, v):
                cx, cy = -wpic / 2 + u * wpic, 6 + v * hpic
                return ((x + cx * math.cos(tilt) - cy * math.sin(tilt)) * k, (y + cx * math.sin(tilt) + cy * math.cos(tilt)) * k)
            kind = (i + int(x0)) % 4
            if kind == 0:   # a sun
                cxy = at(0.5, 0.42)
                d.ellipse((cxy[0] - 14 * k, cxy[1] - 14 * k, cxy[0] + 14 * k, cxy[1] + 14 * k), fill=(255, 201, 60, 255))
                for a in range(8):
                    aa = a * math.pi / 4
                    d.line([(cxy[0] + math.cos(aa) * 19 * k, cxy[1] + math.sin(aa) * 19 * k),
                            (cxy[0] + math.cos(aa) * 27 * k, cxy[1] + math.sin(aa) * 27 * k)], fill=(255, 170, 30, 255), width=3 * k)
            elif kind == 1:  # a house
                d.polygon([at(0.25, 0.85), at(0.75, 0.85), at(0.75, 0.5), at(0.25, 0.5)], fill=(255, 90, 78, 255))
                d.polygon([at(0.18, 0.52), at(0.5, 0.22), at(0.82, 0.52)], fill=(123, 97, 255, 255))
                d.polygon([at(0.44, 0.85), at(0.56, 0.85), at(0.56, 0.66), at(0.44, 0.66)], fill=(255, 201, 60, 255))
            elif kind == 2:  # a flower
                c = at(0.5, 0.4)
                for a in range(5):
                    aa = a * 2 * math.pi / 5
                    px, py = c[0] + math.cos(aa) * 11 * k, c[1] + math.sin(aa) * 11 * k
                    d.ellipse((px - 9 * k, py - 9 * k, px + 9 * k, py + 9 * k), fill=(255, 126, 200, 255))
                d.ellipse((c[0] - 7 * k, c[1] - 7 * k, c[0] + 7 * k, c[1] + 7 * k), fill=(255, 201, 60, 255))
                d.line([c, at(0.5, 0.88)], fill=(76, 175, 80, 255), width=4 * k)
            else:            # a fish
                c = at(0.48, 0.55)
                d.ellipse((c[0] - 22 * k, c[1] - 13 * k, c[0] + 18 * k, c[1] + 13 * k), fill=(49, 198, 244, 255))
                d.polygon([(c[0] + 14 * k, c[1]), (c[0] + 30 * k, c[1] - 12 * k), (c[0] + 30 * k, c[1] + 12 * k)], fill=(49, 160, 230, 255))
                d.ellipse((c[0] - 12 * k, c[1] - 5 * k, c[0] - 6 * k, c[1] + 1 * k), fill=(30, 30, 40, 255))
            # a clothes peg
            pg = at(0.5, -0.02)
            d.rounded_rectangle((pg[0] - 6 * k, pg[1] - 16 * k, pg[0] + 6 * k, pg[1] + 14 * k), 3 * k, fill=(214, 160, 96, 255))
    bunting(-20, 34, 400, 70, 4, 46)
    bunting(1520, 70, 1940, 34, 4, 46)

    # the table along the bottom
    d.rectangle((0, 1004 * k, W, H), fill=(196, 128, 66, 255))
    d.rectangle((0, 1004 * k, W, 1016 * k), fill=(232, 170, 104, 255))
    d.rectangle((0, 990 * k, W, 1004 * k), fill=(120, 76, 40, 70))
    for i in range(14):
        y = (1024 + i * 4.3) * k
        d.line([(0, y + rng.uniform(-2, 2) * k), (W, y + rng.uniform(-2, 2) * k)], fill=(170, 106, 52, 60), width=k)
    # crayons on the table
    for i, (x, colour) in enumerate(((330, CORAL), (372, SUN), (1520, SKY), (1566, LEAF), (1608, GRAPE))):
        ang = rng.uniform(-0.25, 0.25) + (0.5 if i % 2 else -0.4)
        length, r = 96, 9
        c, s = math.cos(ang), math.sin(ang)
        y = 1040
        body = [(x + c * u - s * v, y + s * u + c * v) for u, v in ((-length / 2, -r), (length / 2 - 16, -r), (length / 2, 0),
                                                                   (length / 2 - 16, r), (-length / 2, r))]
        d.polygon([(px * k + 4 * k, py * k + 5 * k) for px, py in body], fill=(80, 40, 20, 70))
        d.polygon([(px * k, py * k) for px, py in body], fill=tuple(int(cc * 255) for cc in colour) + (255,))
        band = [(x + c * u - s * v, y + s * u + c * v) for u, v in ((-length / 2 + 14, -r), (-length / 2 + 30, -r),
                                                                   (-length / 2 + 30, r), (-length / 2 + 14, r))]
        d.polygon([(px * k, py * k) for px, py in band], fill=(255, 255, 255, 120))
    # a jar of brushes on the table, bottom left
    jx, jy = 170, 1000
    for i, (dx, colour) in enumerate(((-18, CORAL), (0, SUN), (16, LEAF))):
        tip = (jx + dx * 2.2, jy - 150 - i * 8)
        d.line([((jx + dx) * k, (jy - 20) * k), (tip[0] * k, tip[1] * k)], fill=(242, 179, 61, 255), width=9 * k)
        d.ellipse(((tip[0] - 9) * k, (tip[1] - 22) * k, (tip[0] + 9) * k, (tip[1] + 6) * k), fill=tuple(int(cc * 255) for cc in colour) + (255,))
    d.rounded_rectangle(((jx - 48) * k, (jy - 70) * k, (jx + 48) * k, (jy + 14) * k), 14 * k, fill=(220, 240, 255, 150),
                        outline=(255, 255, 255, 200), width=3 * k)
    img = img.resize((width, height), Image.LANCZOS)
    # a soft vignette
    v = np.asarray(img, np.float32) / 255
    vig = 1 - 0.18 * np.clip(((xs - width / 2) / (width * 0.62)) ** 2 + ((ys - height * 0.45) / (height * 0.75)) ** 2, 0, 1)
    v = v * vig[..., None]
    return (np.clip(v, 0, 1) * 255 + 0.5).astype(np.uint8)


def sheet_cells():
    """Every HUD picture (Piece cells)."""
    cells = [tray(), slot(), rail(), palette(), blob(), blob_shine(), badge(), card(), tag(), tape(), clip(), ribbon()]
    for name, handle in (("tool_brush", hexc("#F2B33D")),):
        b, t = brush_parts(name, handle=handle)
        cells += [b, t]
    rb, _ = brush_parts("tool_rainbow", rainbow=True, handle=hexc("#7B61FF"))
    cells.append(rb)
    for make in (tool_spray, tool_neon, tool_glitter, tool_bucket):
        cells += list(make())
    cells += [tool_stamp(), tool_eraser()]
    cells += [icon_undo(), icon_clear(), icon_pages(), icon_size(), icon_mirror(), icon_camera(), icon_paper(), icon_photo(),
              icon_hand(), icon_way("strokes"), icon_way("free"), icon_way("two")]
    c, t = cursor()
    cells += [c, t]
    cells += bits() + kid()
    return cells
