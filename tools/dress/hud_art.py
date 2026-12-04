"""Vishu!'s interface and boutique as code (2026-11-23, the console polish): a magic boutique.

The look, chosen from the acclaimed dress-up games (Style Savvy's airy boutique, Infinity Nikki's gilded wardrobe, the
magical-girl transformations, the purikura photo booth) and Tundu's house style (tools/dress/draw.py: smooth shapes 4x
supersampled, soft pillow shading, plum outlines; the brand's palette):

    the mirror      a white-lacquered vanity frame with gold beading, warm bulbs in brass sockets down its sides
    the wardrobe    the categories as jewels in gold bezels on a lacquered strip, the items in cameo frames on another,
                    a gold star sticker on what is worn, fabric dots for its colours, a satin ribbon with the
                    category's name
    the actions     charms hanging from the frame on little chains (a wand, a gift, a star rosette, a camera, an empty
                    hanger), each with a paper tag
    the logo        "Vishu!" in our own candy lettering: a star for the i's dot, a heart for the !'s
    the boutique    the painted room the doll poses in while nobody is in front of the camera (boutique.png)
    the show        theme cards, the stopwatch, velvet curtains and a valance, spotlights, the audience, camera flashes,
                    pose cards, the judges' desk and paddles, the magazine cover, the gift box with the magic fabrics

    motion-service-py/.venv/Scripts/python tools/dress/hud_art.py [--preview] [--only <cell names>]

Writes into unity/MoveItGames/Assets/Games/Dress/Art: dress_ui.png + dress_ui.json (every HUD picture, packed, and the
item thumbnails' places from ui_art.thumbnails), boutique.png, dress_fx.png and the thumbnails (ui_art). --preview also
writes tools/dress/out/hud_sheet.png, out/boutique.png and out/mock_mirror.png (the mirror screen laid out like the game
does, with the doll) for a look before Unity. Units in a cell are half its smaller side (-1..1), y down.
"""
import argparse
import json
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from draw import (INK, Piece, blur, catmull, dilate, ellipse_pts, erode, heart_pts, hexc, pillow, rotate,  # noqa: E402
                  star_pts, sym)
import style as st  # noqa: E402

REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Dress", "Art")
OUT = os.path.join(HERE, "out")

WHITE = (1.0, 1.0, 1.0)
CREAM = hexc("#FFF6EA")
LACQUER = hexc("#FFF4F6")
BLUSH = hexc("#F6CFE0")
PINK = hexc("#FF7EC8")
ROSE = hexc("#FF4F8B")
HOT = hexc("#FF3D8B")
LILAC = hexc("#B08CFF")
GRAPE = hexc("#7B61FF")
MINT = hexc("#63D6A6")
SKY = hexc("#6EC3FF")
SUN = hexc("#FFC93C")
CORAL = hexc("#FF6B5A")
NIGHT = hexc("#141938")
PLUM = INK
GOLD = (1.00, 0.80, 0.30)
GOLD_DEEP = hexc("#9A6414")
GOLD_PALE = hexc("#FFE9A6")
VELVET = hexc("#C2185B")


def cell(name, w, h=None):
    h = h or w
    return Piece(name, w, h, (w / 2, h / 2), min(w, h) / 2)


def arc(cx, cy, r, a0, a1, n=24, ry=None):
    ry = ry if ry is not None else r
    return [(cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * ry) for a in np.linspace(a0, a1, n)]


def rounded(hw, hh, r, n=8, cx=0.0, cy=0.0):
    pts = []
    for (x, y), a0 in (((hw - r, -hh + r), -90), ((hw - r, hh - r), 0), ((-hw + r, hh - r), 90), ((-hw + r, -hh + r), 180)):
        pts += arc(cx + x, cy + y, r, a0, a0 + 90, n)
    return pts


def gold(p, m, radius=0.06, line=0.02, spec=0.75, shininess=20):
    """Polished gold over a mask: a dome's light, a bright highlight, a deep brown-gold line."""
    return st.solid(p, m, GOLD, form=st.dome(p, m, radius), spec=spec, shininess=shininess, line=line,
                    line_color=GOLD_DEEP)


def enamel(p, m, color, radius=0.12, line=0.02, line_color=None, spec=0.6):
    return st.solid(p, m, color, form=st.dome(p, m, radius), spec=spec, shininess=24, line=line,
                    line_color=line_color if line_color is not None else st.deeper(color, 0.55))


def shine(p, cx, cy, rx, ry, angle=-0.6, alpha=0.85):
    """A glossy white highlight (an ellipse, a little blurred)."""
    m = p.mask(rotate(ellipse_pts(cx, cy, rx, ry, 32), angle, cx, cy))
    p.paint(blur(m, p.units(min(rx, ry) * 0.25)), color=WHITE, alpha=alpha)


def twinkle(p, cx, cy, r, color=WHITE, alpha=1.0):
    st.sparkle_star(p, cx, cy, r, color=color, alpha=alpha)


def drop_shadow(p, m, dx=0.0, dy=0.04, soft=0.05, alpha=0.35, color=PLUM):
    """A soft shadow under a mask (painted under what is there)."""
    s = blur(np.roll(np.roll(m, int(p.units(dy)), 0), int(p.units(dx)), 1), p.units(soft))
    p.paint(s, color=color, alpha=alpha, under=True)


# ---------------------------------------------------------------------------------------------------- the mirror

FRAME = 48          # the frame's band on the screen (HUD px), drawn 1:1


def frame_band(p, horizontal, outer_at_low):
    """The frame's profile across its band: a gold lip outside, white lacquer turned like a molding, a gold bead inside,
    the mirror glass's dark edge. In a cell whose band runs along x (horizontal) or y, the outside at the low coordinate
    (top / left) or the high one."""
    X, Y = p.grid()
    across = Y if horizontal else X
    size = (p.h if horizontal else p.w)
    # 0 at the outside .. FRAME at the inside, in cell pixels
    d = (across + 1) * size / 2 if outer_at_low else (1 - across) * size / 2
    return d


def paint_band(p, d, extra=None):
    """Paints the frame's band from d (cell px from the outside); extra: a mask of more frame to paint the same way."""
    band = (d >= 0) & (d < FRAME)
    lip = ((d < 4)).astype(np.float32) * band
    lac = ((d >= 4) & (d < 35)).astype(np.float32)
    bead = ((d >= 35) & (d < 42)).astype(np.float32)
    edge = ((d >= 42) & (d < FRAME)).astype(np.float32)
    # the lacquer turned like a rounded molding: bright toward the outside (the light from above), a soft shadow inside
    t = np.clip((d - 4) / 31, 0, 1)
    tone = 1.0 - 0.10 * t ** 2 + 0.05 * np.exp(-((t - 0.3) / 0.12) ** 2)
    lacquer = np.dstack([np.clip(np.full_like(d, c) * tone, 0, 1) for c in LACQUER])
    blush = np.asarray(BLUSH, np.float32)
    lacquer = lacquer * (1 - 0.45 * t[..., None] ** 3) + blush * 0.45 * t[..., None] ** 3
    p.paint(lac, color=lacquer)
    # the bead: a gold cord, light on its upper side
    u = np.clip((d - 35) / 7, 0, 1)
    gl = np.dstack([np.full_like(d, c) for c in GOLD]) * (0.75 + 0.45 * np.clip(np.sin(u * math.pi), 0, 1) ** 0.7)[..., None]
    gl = np.clip(gl + 0.25 * (np.exp(-((u - 0.35) / 0.15) ** 2))[..., None], 0, 1)
    p.paint(bead, color=gl)
    p.paint(lip, color=np.asarray(GOLD_DEEP) * 1.25)
    # the glass's edge: dark plum, fading into the mirror
    p.paint(edge, color=PLUM, alpha=1.0)
    p.paint(((d >= FRAME) & (d < FRAME + 10)).astype(np.float32) * (1 - (d - FRAME) / 10), color=PLUM, alpha=0.45)


def frame_edge(name, horizontal, outer_at_low):
    """A tile of the frame's straight band (64 px along it), with a gold dot in the bead every tile."""
    w, h = (64, FRAME + 12) if horizontal else (FRAME + 12, 64)
    p = Piece(name, w, h, (w / 2, h / 2), 1.0)   # units = pixels
    ys, xs = np.mgrid[0:p.H, 0:p.W].astype(np.float32) / 4.0 + 0.125
    across = ys if horizontal else xs
    d = across if outer_at_low else ((h if horizontal else w) - across)
    paint_band(p, d)
    return p


def frame_corner(name, sx, sy):
    """A corner: the band turning round a quarter circle inside (radius 72), a gold scroll and a heart gem on it.
    sx, sy: -1 = the left / top corner."""
    S = 168
    p = Piece(name, S, S, (S / 2, S / 2), 1.0)
    ys, xs = np.mgrid[0:p.H, 0:p.W].astype(np.float32) / 4.0 + 0.125
    # distances from the two outer edges of this corner
    ex = xs if sx < 0 else S - xs
    ey = ys if sy < 0 else S - ys
    R = 72.0   # the inner rounding: the band's inner edge is a quarter circle round (FRAME + R, FRAME + R)
    cx, cy = FRAME + R, FRAME + R
    # distance from the outside of a rounded band: outside straight, inside rounded
    inner = np.where((ex < cx) & (ey < cy), np.hypot(cx - ex, cy - ey) - R, np.minimum(ex, ey) * 0 + 1e9)
    d_inner = np.where((ex < cx) & (ey < cy), FRAME - np.clip(inner, -1e9, 1e9), np.minimum(ex, ey))
    d = np.minimum(np.minimum(ex, ey), np.where((ex < cx) & (ey < cy), d_inner, 1e9))
    # where the inner circle lies beyond the straight band, d follows the circle
    d = np.where((ex < cx) & (ey < cy), np.minimum(np.minimum(ex, ey), FRAME - (np.hypot(cx - ex, cy - ey) - R)), d)
    paint_band(p, d)
    # the ornament: a gold scroll curling out of the corner, a heart gem in it
    def P(x, y):   # corner-local (x, y from the outer corner, inward) -> cell px
        return ((x if sx < 0 else S - x), (y if sy < 0 else S - y))

    def to_units(pts):
        return [((x - S / 2), (y - S / 2)) for x, y in pts]
    scroll = [P(10, 70), P(16, 40), P(40, 16), P(70, 10), P(92, 22), P(84, 40), P(64, 36), P(52, 52), P(58, 70),
              P(44, 86), P(26, 90)]
    m = p.line_mask(to_units(catmull(scroll, False, 8)), 7.0)
    gold(p, m, radius=3.0, line=1.4)
    for (x, y, r) in ((92, 22, 6.5), (26, 90, 6.5)):
        bm = p.circle_mask(*to_units([P(x, y)])[0], r)
        gold(p, bm, radius=3.0, line=1.2)
    hx, hy = to_units([P(30, 30)])[0]
    hm = p.mask(heart_pts(hx, hy, 15))
    gold(p, dilate(hm, p.units(3.5)), radius=2.0, line=1.2)
    enamel(p, hm, ROSE, radius=6, line=0)
    shine(p, hx - 4, hy - 5, 4.5, 2.6, alpha=0.9)
    return p


def bulb():
    """A vanity bulb seen from the front: a big frosted warm globe, a hot core, a thin brass rim behind it (the glow is
    a separate picture: it twinkles)."""
    p = cell("bulb", 72)
    rim = p.circle_mask(0, 0, 0.94)
    gold(p, rim, radius=0.08, line=0.04, spec=0.5)
    globe = p.circle_mask(0, 0, 0.8)
    X, Y = p.grid()
    r = np.hypot(X + 0.1, Y + 0.12)
    warm = np.dstack([np.full_like(r, 1.0), np.clip(1.0 - 0.16 * r, 0, 1), np.clip(0.93 - 0.3 * r, 0, 1)])
    p.paint(globe, color=warm)
    p.paint(blur(p.circle_mask(-0.05, -0.05, 0.42), p.units(0.12)), color=WHITE, alpha=0.9)
    p.paint(blur(p.circle_mask(-0.3, -0.34, 0.14), p.units(0.04)), color=WHITE, alpha=0.95)
    return p


def bulb_glow():
    p = cell("bulb_glow", 128)
    X, Y = p.grid()
    r = np.hypot(X, Y)
    p.paint(np.clip(1 - r, 0, 1) ** 2.4, color=(1.0, 0.86, 0.6))
    return p


# ---------------------------------------------------------------------------------------------------- the wardrobe

def strip(name="strip"):
    """The lacquered strip behind a column (nine pieces: corners of 40 px): cream lacquer in a gold rim, a soft
    inner shadow, a satin sheen down its middle."""
    S = 120
    p = cell(name, S)
    outer = p.mask(rounded(0.98, 0.98, 0.62, 10))
    gold(p, outer, radius=0.12, line=0.025)
    inner = p.mask(rounded(0.86, 0.86, 0.5, 10))
    X, Y = p.grid()
    tone = 1.0 - 0.06 * np.abs(X) ** 2
    body = np.dstack([np.full_like(X, c) for c in LACQUER]) * tone[..., None]
    p.paint(inner, color=body)
    # the inner shadow along the top and left edges (the strip is a shallow tray)
    shade = np.clip(inner - blur(np.roll(np.roll(inner, int(p.units(0.06)), 0), int(p.units(0.04)), 1), p.units(0.05)), 0, 1)
    p.paint(shade, color=BLUSH, alpha=0.9)
    p.paint(blur(inner * np.exp(-(X / 0.25) ** 2), p.units(0.05)), color=WHITE, alpha=0.35)
    return p


def gem_bezel():
    """A category's setting: a gold bezel with beading round the stone (the stone: gem_dome, tinted by the game)."""
    p = cell("gem_bezel", 168)
    ring = np.clip(p.circle_mask(0, 0, 0.97) - p.circle_mask(0, 0, 0.79), 0, 1)
    gold(p, ring, radius=0.1, line=0.025)
    for k in range(20):
        a = 2 * math.pi * k / 20
        bm = p.circle_mask(math.cos(a) * 0.885, math.sin(a) * 0.885, 0.05)
        gold(p, bm, radius=0.04, line=0.0, spec=0.9, shininess=12)
    # the stone's seat: a thin dark line inside the bezel
    p.paint(np.clip(p.circle_mask(0, 0, 0.8) - p.circle_mask(0, 0, 0.77), 0, 1), color=GOLD_DEEP, alpha=0.9)
    return p


def gem_dome():
    """The stone (white, tinted by the game): a domed cabochon, brighter at the top left, deeper below."""
    p = cell("gem_dome", 168)
    m = p.circle_mask(0, 0, 0.78)
    X, Y = p.grid()
    r = np.hypot(X + 0.18, Y + 0.25)
    g = np.clip(1.02 - 0.28 * r ** 1.6, 0.55, 1.0)
    rim = np.clip((np.hypot(X, Y) - 0.62) / 0.16, 0, 1)
    g = g * (1 - 0.18 * rim)
    p.paint(m, color=np.dstack([g, g, g]))
    return p


def gem_shine():
    """The stone's gloss (white, over the tinted stone and its icon)."""
    p = cell("gem_shine", 168)
    m = p.circle_mask(0, 0, 0.78)
    arc_m = p.mask(rotate(ellipse_pts(-0.2, -0.42, 0.46, 0.2, 48), -0.5, -0.2, -0.42)) * m
    p.paint(blur(arc_m, p.units(0.04)), color=WHITE, alpha=0.55)
    p.paint(blur(p.circle_mask(0.42, 0.46, 0.07), p.units(0.03)), color=WHITE, alpha=0.6)
    return p


def gem_halo():
    """The chosen category's glow (white, tinted)."""
    p = cell("gem_halo", 196)
    X, Y = p.grid()
    r = np.hypot(X, Y)
    ring = np.exp(-((r - 0.78) / 0.14) ** 2) + 0.35 * np.clip(1 - r, 0, 1)
    p.paint(np.clip(ring, 0, 1), color=WHITE)
    for k in range(8):
        a = 2 * math.pi * k / 8 + 0.2
        twinkle(p, math.cos(a) * 0.86, math.sin(a) * 0.86, 0.09 if k % 2 else 0.06)
    return p


def cameo():
    """An item's frame: a slim gold bezel round a cream dish (the thumbnail sits in it)."""
    p = cell("cameo", 168)
    ring = np.clip(p.circle_mask(0, 0, 0.97) - p.circle_mask(0, 0, 0.86), 0, 1)
    gold(p, ring, radius=0.06, line=0.02)
    dish = p.circle_mask(0, 0, 0.86)
    X, Y = p.grid()
    r = np.hypot(X, Y)
    body = np.dstack([np.full_like(r, c) for c in CREAM]) * (1 - 0.05 * r[..., None] ** 2)
    blush = np.asarray(hexc("#FBE3EE"), np.float32)
    body = body * (1 - 0.6 * np.clip((r - 0.5) / 0.36, 0, 1)[..., None]) + blush * 0.6 * np.clip((r - 0.5) / 0.36, 0, 1)[..., None]
    p.paint(dish, color=body)
    p.paint(np.clip(dish - blur(np.roll(dish, int(p.units(0.05)), 0), p.units(0.04)), 0, 1), color=hexc("#E6B7CF"), alpha=0.7)
    return p


def cameo_worn():
    """The worn item's frame: the gold bezel thicker, glowing, with a beaded ring."""
    p = cell("cameo_worn", 196)
    X, Y = p.grid()
    r = np.hypot(X, Y)
    p.paint(np.clip(np.exp(-((r - 0.86) / 0.12) ** 2), 0, 1), color=GOLD_PALE, alpha=0.9)
    ring = np.clip(p.circle_mask(0, 0, 0.86) - p.circle_mask(0, 0, 0.74), 0, 1)
    gold(p, ring, radius=0.06, line=0.018)
    for k in range(16):
        a = 2 * math.pi * k / 16
        gold(p, p.circle_mask(math.cos(a) * 0.8, math.sin(a) * 0.8, 0.035), radius=0.03, line=0.0, spec=0.9)
    return p


def star_sticker():
    """A gold star sticker (the worn item, a star won): a white die-cut edge, a soft shadow."""
    p = cell("star_sticker", 96)
    s = p.mask(star_pts(0, 0.05, 0.8, 0.5, 5, round_=1))
    drop_shadow(p, dilate(s, p.units(0.1)), dy=0.06, soft=0.05, alpha=0.3)
    p.paint(dilate(s, p.units(0.1)), color=WHITE)
    gold(p, s, radius=0.25, line=0.035)
    shine(p, -0.2, -0.15, 0.18, 0.08, alpha=0.8)
    return p


def swatch():
    """A colour's dot: a fabric-covered button (white, tinted), a darker rim, a highlight."""
    p = cell("swatch", 48)
    m = p.circle_mask(0, 0, 0.86)
    X, Y = p.grid()
    g = np.clip(1.0 - 0.25 * np.hypot(X + 0.2, Y + 0.25), 0.6, 1)
    p.paint(dilate(m, p.units(0.1)), color=(0.35, 0.3, 0.4), alpha=0.6)
    p.paint(m, color=np.dstack([g, g, g]))
    return p


def ribbon_end(name, left):
    """A satin ribbon's end (pink, gold edges): the band ends here and folds back into a swallowtail tail behind it, a
    little lower. The middle (ribbon_mid) is stretched between the two ends."""
    w, h = 96, 112
    p = Piece(name, w, h, (w / 2, h / 2), h / 2)       # units: 56 px; x -0.86 .. 0.86
    s = -1 if left else 1                               # outward
    tail = p.mask([(-0.2 * s, -0.24), (0.84 * s, -0.24), (0.56 * s, 0.22), (0.84 * s, 0.68), (-0.2 * s, 0.68)])
    st.solid(p, tail, st.deeper(HOT, 0.35), form=st.dome(p, tail, 0.12), line=0.035, line_color=PLUM)
    p.paint(np.clip(tail - p.mask([(-0.2 * s, -0.17), (0.74 * s, -0.17), (0.5 * s, 0.22), (0.74 * s, 0.61), (-0.2 * s, 0.61)]), 0, 1),
            color=GOLD, alpha=0.9)
    fold = p.mask([(-0.06 * s, 0.32), (0.18 * s, 0.32), (0.18 * s, 0.56)])
    p.paint(dilate(fold, p.units(0.03)), color=PLUM)
    p.paint(fold, color=st.deeper(HOT, 0.65))
    band = p.mask([(-0.9 * s, -0.62), (0.18 * s, -0.62), (0.18 * s, 0.32), (-0.9 * s, 0.32)])
    ribbon_body(p, band)
    return p


def ribbon_body(p, band):
    X, Y = p.grid()
    t = np.clip((Y + 0.62) / 0.94, 0, 1)
    sheen = 0.88 + 0.25 * np.exp(-((t - 0.3) / 0.14) ** 2) - 0.2 * t ** 2
    body = np.clip(np.asarray(HOT, np.float32) * sheen[..., None] + 0.12 * np.exp(-((t - 0.3) / 0.08) ** 2)[..., None], 0, 1)
    p.paint(dilate(band, p.units(0.03)), color=PLUM)
    p.paint(band, color=body)
    edge = ((t < 0.09) | (t > 0.91)).astype(np.float32) * band
    p.paint(edge, color=GOLD)
    p.paint(((t > 0.09) & (t < 0.12)).astype(np.float32) * band, color=GOLD_DEEP, alpha=0.6)
    p.paint(((t > 0.88) & (t < 0.91)).astype(np.float32) * band, color=GOLD_DEEP, alpha=0.6)


def ribbon_mid():
    w, h = 64, 112
    p = Piece("ribbon_mid", w, h, (w / 2, h / 2), h / 2)
    band = p.mask([(-2, -0.62), (2, -0.62), (2, 0.32), (-2, 0.32)])
    ribbon_body(p, band)
    return p


def tag():
    """A paper tag (nine pieces, corners of 22 px): cream card, a thin gold line inside, a soft shadow."""
    S = 96
    p = cell("tag", S)
    m = p.mask(rounded(0.9, 0.82, 0.42, 10))
    drop_shadow(p, m, dy=0.08, soft=0.06, alpha=0.4)
    p.fill(m, color=CREAM, outline=0.04, ink=PLUM)
    p.paint(np.clip(p.mask(rounded(0.74, 0.66, 0.3, 10)) - p.mask(rounded(0.7, 0.62, 0.27, 10)), 0, 1), color=GOLD, alpha=0.9)
    return p


def plate():
    """A dark plum plate for words over busy pictures (nine pieces): a glossy lacquer, a gold rim."""
    S = 96
    p = cell("plate", S)
    m = p.mask(rounded(0.92, 0.84, 0.46, 10))
    drop_shadow(p, m, dy=0.07, soft=0.06, alpha=0.4, color=(0.05, 0.03, 0.1))
    gold(p, m, radius=0.08, line=0.03)
    inner = p.mask(rounded(0.82, 0.74, 0.38, 10))
    X, Y = p.grid()
    t = np.clip((Y + 0.74) / 1.48, 0, 1)
    body = np.asarray(hexc("#3A2152"), np.float32) * (1 - 0.35 * t[..., None]) + np.asarray(hexc("#1E1233"), np.float32) * 0.35 * t[..., None]
    p.paint(inner, color=body)
    p.paint(inner * np.clip(1 - (Y + 0.74) / 0.5, 0, 1), color=WHITE, alpha=0.12)
    return p


# ---------------------------------------------------------------------------------------------------- the charms

def charm_cell(name):
    p = cell(name, 176)
    return p


def jump_ring(p, x=0.0, y=-0.86):
    ring = np.clip(p.circle_mask(x, y, 0.13) - p.circle_mask(x, y, 0.07), 0, 1)
    gold(p, ring, radius=0.03, line=0.02)


def charm_magic():
    """A wand: a pink handle with gold bands, a big gold star crowned with sparkles."""
    p = charm_cell("charm_magic")
    jump_ring(p, 0.3, -0.88)
    handle = p.line_mask([(-0.55, 0.72), (0.12, 0.0)], 0.17)
    enamel(p, handle, PINK, radius=0.06, line=0.03, line_color=PLUM)
    for t in (0.25, 0.55):
        x, y = -0.55 + 0.67 * t, 0.72 - 0.72 * t
        band = p.line_mask([(x - 0.04, y + 0.043), (x + 0.04, y - 0.043)], 0.22)
        gold(p, band, radius=0.04, line=0.02)
    s = p.mask(star_pts(0.25, -0.2, 0.6, 0.5, 5, round_=1))
    gold(p, s, radius=0.18, line=0.035)
    enamel(p, p.mask(star_pts(0.25, -0.18, 0.28, 0.5, 5, round_=1)), hexc("#FFF1B8"), radius=0.1, line=0)
    shine(p, 0.08, -0.38, 0.14, 0.06)
    twinkle(p, -0.38, -0.55, 0.2)
    twinkle(p, 0.78, 0.25, 0.14)
    twinkle(p, -0.62, -0.1, 0.1)
    return p


def charm_gift():
    """A gift box: pink with a gold ribbon and a big bow (Surprise)."""
    p = charm_cell("charm_gift")
    box = p.mask(rounded(0.6, 0.42, 0.1, 6, cy=0.32))
    enamel(p, box, PINK, radius=0.14, line=0.035, line_color=PLUM)
    lid = p.mask(rounded(0.7, 0.16, 0.08, 6, cy=-0.16))
    enamel(p, lid, hexc("#FF9AD5"), radius=0.1, line=0.035, line_color=PLUM)
    v = p.mask([(-0.1, -0.3), (0.1, -0.3), (0.1, 0.74), (-0.1, 0.74)])
    gold(p, v * np.clip(box + lid, 0, 1), radius=0.05, line=0.0)
    for s in (-1, 1):
        loop = p.mask(catmull([(0.0, -0.32), (0.32 * s, -0.7), (0.62 * s, -0.56), (0.4 * s, -0.32)], True, 10))
        gold(p, loop, radius=0.08, line=0.03)
        p.paint(p.mask(catmull([(0.08 * s, -0.36), (0.32 * s, -0.6), (0.45 * s, -0.5), (0.3 * s, -0.36)], True, 8)),
                color=GOLD_DEEP, alpha=0.55)
    knot = p.circle_mask(0, -0.34, 0.12)
    gold(p, knot, radius=0.06, line=0.025)
    shine(p, -0.36, 0.08, 0.14, 0.06)
    twinkle(p, 0.7, -0.78, 0.13)
    jump_ring(p, 0.0, -0.84)
    return p


def charm_show():
    """A star rosette: a gold star on a pink pleated rosette with two ribbon tails (the fashion show)."""
    p = charm_cell("charm_show")
    for s in (-1, 1):
        tail = p.mask([(0.0, 0.2), (0.26 * s, 0.2), (0.4 * s, 0.86), (0.26 * s, 0.74), (0.12 * s, 0.86)])
        enamel(p, tail, ROSE if s < 0 else HOT, radius=0.05, line=0.03, line_color=PLUM)
    pleats = []
    for k in range(32):
        a = 2 * math.pi * k / 32
        r = 0.64 if k % 2 == 0 else 0.55
        pleats.append((math.cos(a) * r, -0.05 + math.sin(a) * r))
    ros = p.mask(pleats)
    enamel(p, ros, PINK, radius=0.12, line=0.03, line_color=PLUM)
    gold(p, p.circle_mask(0, -0.05, 0.44), radius=0.1, line=0.025)
    s = p.mask(star_pts(0, -0.03, 0.36, 0.5, 5, round_=1))
    enamel(p, s, hexc("#FFF6D6"), radius=0.1, line=0.025, line_color=GOLD_DEEP)
    shine(p, -0.12, -0.2, 0.1, 0.05)
    jump_ring(p, 0.0, -0.84)
    return p


def charm_photo():
    """A pastel camera with a big lens and a flash."""
    p = charm_cell("charm_photo")
    body = p.mask(rounded(0.74, 0.46, 0.16, 8, cy=0.16))
    enamel(p, body, hexc("#9FD8FF"), radius=0.14, line=0.035, line_color=PLUM)
    top = p.mask(rounded(0.24, 0.12, 0.06, 6, cx=-0.22, cy=-0.36))
    enamel(p, top, hexc("#7CC3F5"), radius=0.06, line=0.03, line_color=PLUM)
    band = p.mask(rounded(0.74, 0.1, 0.04, 4, cy=0.3))
    p.paint(band * body, color=hexc("#FF9AD5"))
    lens = p.circle_mask(0.08, 0.16, 0.34)
    gold(p, lens, radius=0.1, line=0.03)
    p.paint(p.circle_mask(0.08, 0.16, 0.25), color=hexc("#2E2246"))
    p.paint(p.circle_mask(0.08, 0.16, 0.16), color=hexc("#5B4C9A"))
    shine(p, -0.0, 0.06, 0.08, 0.05, alpha=0.95)
    flash = p.mask(rounded(0.1, 0.07, 0.03, 4, cx=0.5, cy=-0.12))
    p.fill(flash, color=hexc("#FFF6C8"), outline=0.02)
    shine(p, -0.44, -0.08, 0.16, 0.06)
    jump_ring(p, 0.0, -0.84)
    return p


def charm_clear():
    """An empty hanger (everything off)."""
    p = charm_cell("charm_clear")
    hook = p.line_mask(catmull([(0.0, -0.1), (0.0, -0.36), (0.14, -0.48), (0.18, -0.64), (0.06, -0.76), (-0.1, -0.7)],
                               False, 10), 0.08)
    gold(p, hook, radius=0.03, line=0.02)
    bar = p.line_mask([(-0.76, 0.42), (0.0, -0.12), (0.76, 0.42)], 0.11)
    bottom = p.line_mask([(-0.78, 0.44), (0.78, 0.44)], 0.1)
    wood = np.clip(bar + bottom, 0, 1)
    enamel(p, wood, hexc("#F9F2FF"), radius=0.05, line=0.03, line_color=PLUM)
    p.paint(p.circle_mask(0, -0.1, 0.08), color=GOLD)
    twinkle(p, 0.6, -0.5, 0.14)
    return p


def charm_undo():
    p = charm_cell("charm_undo")
    disc = p.circle_mask(0, 0.06, 0.66)
    enamel(p, disc, LILAC, radius=0.18, line=0.035, line_color=PLUM)
    arc_pts = [(math.cos(a) * 0.36 + 0.04, math.sin(a) * 0.34 + 0.1) for a in np.linspace(-math.pi * 0.95, math.pi * 0.55, 18)]
    p.paint(p.line_mask(arc_pts, 0.13), color=WHITE)
    tip = arc_pts[0]
    p.paint(p.mask([(tip[0] - 0.24, tip[1] - 0.02), (tip[0] + 0.18, tip[1] - 0.24), (tip[0] + 0.14, tip[1] + 0.22)]), color=WHITE)
    shine(p, -0.25, -0.25, 0.18, 0.07)
    jump_ring(p, 0.0, -0.84)
    return p


def charm_ready():
    """A mint badge with a check (Ready!)."""
    p = charm_cell("charm_ready")
    disc = p.mask(heart_pts(0, 0.08, 0.72))
    enamel(p, disc, hexc("#4ED6A0"), radius=0.18, line=0.035, line_color=PLUM)
    p.paint(p.line_mask([(-0.3, 0.06), (-0.08, 0.28), (0.34, -0.16)], 0.14), color=WHITE)
    shine(p, -0.3, -0.24, 0.16, 0.07)
    twinkle(p, 0.62, -0.5, 0.13)
    jump_ring(p, 0.0, -0.84)
    return p


def charm_mirror():
    """A hand mirror (back to the mirror)."""
    p = charm_cell("charm_mirror")
    handle = p.line_mask([(0.0, 0.2), (0.0, 0.86)], 0.16)
    enamel(p, handle, PINK, radius=0.05, line=0.03, line_color=PLUM)
    rim = p.mask(ellipse_pts(0, -0.18, 0.5, 0.56, 48))
    gold(p, rim, radius=0.1, line=0.03)
    glass = p.mask(ellipse_pts(0, -0.18, 0.38, 0.44, 48))
    X, Y = p.grid()
    t = np.clip((Y + 0.6) / 0.9, 0, 1)
    g = np.asarray(hexc("#BEE9FF"), np.float32) * (1 - t[..., None]) + np.asarray(hexc("#E3D4FF"), np.float32) * t[..., None]
    p.paint(glass, color=g)
    p.paint(p.mask([(-0.3, -0.36), (-0.12, -0.52), (0.18, 0.06), (0.0, 0.2)]) * glass, color=WHITE, alpha=0.6)
    jump_ring(p, 0.0, -0.86)
    return p


def chain():
    """Two links of a gold chain (repeated down from the frame to a charm): a ring seen flat, one seen edge on."""
    w, h = 28, 40
    p = Piece("chain", w, h, (w / 2, h / 2), w / 2)    # units: 14 px; y -1.43 .. 1.43
    ring = np.clip(p.mask(ellipse_pts(0, -0.7, 0.62, 0.78, 32)) - p.mask(ellipse_pts(0, -0.7, 0.3, 0.46, 24)), 0, 1)
    gold(p, ring, radius=0.12, line=0.08)
    bar = p.mask(rounded(0.2, 0.74, 0.18, 6, cy=0.72))
    gold(p, bar, radius=0.1, line=0.08)
    return p


# ---------------------------------------------------------------------------------------------------- the cursor

def cursor_star():
    """A hand's pointer: a sparkling star (white core, the hand's colour round it is the glow's tint)."""
    p = cell("cursor_star", 112)
    s = p.mask(star_pts(0, 0.02, 0.62, 0.45, 5, round_=1))
    p.paint(dilate(s, p.units(0.12)), color=PLUM, alpha=0.6)
    p.paint(dilate(s, p.units(0.07)), color=WHITE)
    enamel(p, s, hexc("#FFF4B8"), radius=0.16, line=0.0)
    shine(p, -0.16, -0.16, 0.14, 0.06)
    twinkle(p, 0.62, -0.6, 0.16)
    twinkle(p, -0.7, 0.5, 0.1)
    return p


def dwell_dot():
    p = cell("dwell_dot", 40)
    m = p.circle_mask(0, 0, 0.8)
    p.paint(dilate(m, p.units(0.12)), color=PLUM, alpha=0.6)
    X, Y = p.grid()
    g = np.clip(1.05 - 0.3 * np.hypot(X + 0.3, Y + 0.3), 0.6, 1)
    p.paint(m, color=np.dstack([g, g, g]))
    return p


# ---------------------------------------------------------------------------------------------------- the logo

def letters():
    """'Vishu!' as strokes (x right, y down; the baseline at 0, the cap height 1), each letter a little turned."""
    L = []

    def turn(pts, a, cx, cy, dx=0.0):
        c, s = math.cos(a), math.sin(a)
        return [(cx + dx + (x - cx) * c - (y - cy) * s, cy + (x - cx) * s + (y - cy) * c) for x, y in pts]

    L.append(("V", turn([(0.0, -1.0), (0.34, -0.02), (0.68, -1.0)], -0.07, 0.34, -0.5), None))
    L.append(("i", turn([(1.0, -0.62), (1.0, -0.02)], 0.06, 1.0, -0.3), ("star", 1.02, -0.97)))
    s_pts = catmull([(1.58, -0.53), (1.44, -0.62), (1.28, -0.58), (1.24, -0.44), (1.36, -0.33), (1.52, -0.26), (1.58, -0.12),
                     (1.48, -0.01), (1.3, -0.02), (1.2, -0.1)], False, 8)
    L.append(("s", turn(s_pts, -0.05, 1.4, -0.3, 0.14), None))
    h_stem = [(1.86, -1.04), (1.86, -0.02)]
    h_arch = catmull([(1.86, -0.36), (1.97, -0.56), (2.12, -0.6), (2.24, -0.48), (2.26, -0.3), (2.26, -0.02)], False, 8)
    L.append(("h", turn(h_stem, 0.05, 2.06, -0.5, 0.24), None))
    L.append(("h2", turn(h_arch, 0.05, 2.06, -0.5, 0.24), None))
    u_pts = catmull([(2.54, -0.6), (2.54, -0.22), (2.62, -0.05), (2.78, -0.0), (2.92, -0.08), (2.98, -0.24)], False, 8)
    L.append(("u", turn(u_pts, -0.06, 2.76, -0.3, 0.34), None))
    L.append(("u2", turn([(2.98, -0.62), (2.98, -0.02)], -0.06, 2.76, -0.3, 0.34), None))
    L.append(("!", turn([(3.3, -1.02), (3.27, -0.36)], 0.1, 3.28, -0.6, 0.42), ("heart", 3.67, -0.02)))
    return L


def logo(name="logo", width=1024, height=384, fill_top=HOT, fill_bottom=hexc("#B04BE0"), white_ring=True):
    """The game's name in candy lettering: thick rounded strokes, a pink-to-violet gloss, a white ring, a plum
    outline and shadow; a gold star dots the i, a heart the !."""
    p = Piece(name, width, height, (width * 0.05, height * 0.8), height * 0.58)
    stroke_w = 0.27
    M = np.zeros((p.H, p.W), np.float32)
    dots = []
    for _, pts, dot in letters():
        M = np.maximum(M, p.line_mask(pts, stroke_w))
        if dot:
            dots.append(dot)
    # a thick polyline's segments leave hairline cracks at their joints (they showed as white spokes): close them
    M = erode(dilate(M, 6), 6)
    star_m = np.zeros_like(M)
    heart_m = np.zeros_like(M)
    for kind, x, y in dots:
        if kind == "star":
            star_m = np.maximum(star_m, p.mask(star_pts(x, y, 0.27, 0.48, 5, round_=1)))
        else:
            heart_m = np.maximum(heart_m, p.mask(heart_pts(x, y + 0.02, 0.17)))
    allm = np.clip(M + star_m + heart_m, 0, 1)
    # the outline and a soft shadow down-right
    out = dilate(allm, p.units(0.13 if white_ring else 0.07))
    sh = blur(np.roll(np.roll(out, int(p.units(0.06)), 0), int(p.units(0.035)), 1), p.units(0.025))
    p.paint(sh, color=(0.12, 0.05, 0.2), alpha=0.55)
    p.paint(out, color=PLUM)
    if white_ring:
        p.paint(dilate(allm, p.units(0.075)), color=WHITE)
    # the fill: a gradient down the letters, lit like candy
    X, Y = p.grid()
    t = np.clip((Y + 1.0) / 1.0, 0, 1)[..., None]
    fill = np.asarray(fill_top, np.float32) * (1 - t) + np.asarray(fill_bottom, np.float32) * t
    # round and lit from the top left, from the blurred mask (a distance transform's spokes showed on the curves)
    b = blur(M, p.units(0.07))
    inside = np.clip((b - 0.5) * 2.2, 0, 1)
    light = (0.8 + 0.2 * inside + 0.14 * pillow(M, p.units(0.06)))[..., None]
    p.paint(M, color=np.clip(fill * light, 0, 1))
    # gloss: a white streak along the top of every stroke
    top = np.clip(M - np.roll(dilate(M, p.units(0.01)), int(p.units(0.075)), 0), 0, 1) * erode(M, p.units(0.03))
    p.paint(blur(top, p.units(0.012)), color=WHITE, alpha=0.75)
    gold(p, star_m, radius=0.08, line=0.0)
    p.paint(blur(p.mask(star_pts(dots[0][1], dots[0][2] + 0.01, 0.12, 0.5, 5, round_=1)), p.units(0.01)), color=hexc("#FFF6C8"),
            alpha=0.8)
    enamel(p, heart_m, hexc("#FF5C9E"), radius=0.06, line=0)
    shine(p, dots[1][1] - 0.04, dots[1][2] - 0.01, 0.05, 0.025)
    for (x, y, r) in ((0.72, -1.08, 0.13), (2.78, -0.95, 0.1), (3.95, -0.5, 0.09), (-0.08, -0.2, 0.08)):
        twinkle(p, x, y, r)
    return p


# ---------------------------------------------------------------------------------------------------- the boutique

def garment(kind, color, w=220, h=520):
    """A dress on a gold hanger, for the boutique's rail (a Piece: units = half the width)."""
    p = Piece("garment", w, h, (w / 2, 30), w / 2)
    c = np.asarray(color, np.float32)
    hook = p.line_mask(catmull([(0.0, 0.18), (0.0, 0.05), (0.08, -0.02), (0.06, -0.1), (-0.02, -0.1)], False, 8), 0.035)
    gold(p, hook, radius=0.01, line=0.01)
    span = {"gown": 0.46, "sundress": 0.3, "tutu": 0.5, "coat": 0.8}[kind]
    hanger = p.line_mask([(-span, 0.4), (0.0, 0.16), (span, 0.4)], 0.06)
    if kind == "gown":
        body = sym([(0, 0.3), (0.3, 0.32), (0.5, 0.48), (0.4, 0.62), (0.34, 1.0), (0.4, 1.3), (0.7, 2.2), (0.9, 3.15), (0, 3.25)])
    elif kind == "sundress":
        body = sym([(0, 0.32), (0.18, 0.3), (0.26, 0.46), (0.36, 0.95), (0.62, 1.7), (0.78, 2.3), (0, 2.38)])
    elif kind == "tutu":
        body = sym([(0, 0.3), (0.32, 0.34), (0.52, 0.5), (0.42, 0.72), (0.36, 1.05), (0.96, 1.5), (0.88, 1.68), (0, 1.72)])
    else:   # coat
        body = sym([(0, 0.28), (0.44, 0.34), (0.86, 0.6), (0.8, 1.45), (0.62, 1.42), (0.56, 0.9), (0.52, 2.0), (0, 2.02)])
    m = p.mask(catmull(body, True, 8))
    st.solid(p, m, c, form=st.cylinder(m, depth=0.8), folds=st.hanging_folds(p, -0.9, 0.9, 7, 0.02, 0.9, 3.2, seed=len(kind)),
             spec=0.35, shininess=16, line=0.012, line_color=st.deeper(c, 0.6), valley=0.15)
    if kind == "gown":
        for k in range(5):
            st.gem(p, -0.2 + 0.1 * k, 0.75, 0.035, (1, 1, 1), sparkle=False)
    if kind == "tutu":
        st.tulle(p, p.mask(catmull(sym([(0, 1.0), (0.4, 1.02), (1.0, 1.5), (0.92, 1.72), (0, 1.75)]), True, 8)), alpha=0.55)
    if kind == "coat":
        for y in (0.7, 1.0, 1.3):
            st.gem(p, 0.0, y, 0.04, (0.95, 0.9, 1.0), sparkle=False)
    enamel(p, hanger, hexc("#F3E9FF"), radius=0.02, line=0.01, line_color=PLUM)
    return p


def hatbox(color, stripes, w=210, h=170):
    p = Piece("hatbox", w, h, (w / 2, h / 2), w / 2)
    body = p.mask(rounded(0.9, 0.5, 0.1, 6, cy=0.25))
    X, Y = p.grid()
    band = (np.sin(X * 14) > 0.3).astype(np.float32) if stripes else np.zeros_like(X)
    col = np.asarray(color, np.float32)
    col2 = np.asarray(WHITE, np.float32)
    st.solid(p, body, color, form=st.cylinder(body, depth=0.5), line=0.015, line_color=st.deeper(color, 0.6))
    p.paint(body * band, color=col2, alpha=0.55)
    lid = p.mask(ellipse_pts(0, -0.28, 0.96, 0.2, 48))
    st.solid(p, lid, st.lighter(color, 0.25), form=st.dome(p, lid, 0.08), line=0.015, line_color=st.deeper(color, 0.6))
    bow_m = p.mask(catmull([(0, -0.3), (-0.3, -0.52), (-0.36, -0.3), (0, -0.3), (0.36, -0.3), (0.3, -0.52)], True, 6))
    gold(p, bow_m, radius=0.03, line=0.01)
    return p


def shoes(color, w=150, h=90):
    p = Piece("shoes", w, h, (w / 2, h / 2), w / 2)
    for dx in (-0.36, 0.34):
        sole = p.mask(catmull([(dx - 0.42, 0.2), (dx - 0.1, 0.28), (dx + 0.36, 0.1), (dx + 0.42, -0.06), (dx + 0.3, -0.12),
                               (dx + 0.06, 0.02), (dx - 0.3, -0.1), (dx - 0.44, 0.0)], True, 8))
        st.solid(p, sole, color, form=st.dome(p, sole, 0.08), spec=0.6, shininess=26, line=0.02, line_color=st.deeper(color, 0.6))
        heel = p.line_mask([(dx + 0.36, 0.06), (dx + 0.38, 0.5)], 0.06)
        st.solid(p, heel, st.deeper(color, 0.3), line=0.015, line_color=PLUM)
    return p


def sweaters(colors, w=150, h=110):
    """A stack of folded sweaters."""
    p = Piece("sweaters", w, h, (w / 2, h), w / 2)
    y = 0.0
    for k, c in enumerate(colors):
        m = p.mask(rounded(0.82 - 0.04 * k, 0.12, 0.08, 6, cy=y - 0.13))
        st.solid(p, m, c, form=st.dome(p, m, 0.06), line=0.02, line_color=st.deeper(c, 0.6))
        p.paint(p.mask(rounded(0.5 - 0.04 * k, 0.025, 0.02, 4, cy=y - 0.2)), color=st.deeper(c, 0.25), alpha=0.7)
        y -= 0.27
    return p


def perfume(color, w=70, h=110):
    """A perfume bottle: a faceted glass with a gold cap."""
    p = Piece("perfume", w, h, (w / 2, h), w / 2)
    glass = p.mask(rounded(0.8, 0.62, 0.3, 8, cy=-0.75))
    c = np.asarray(color, np.float32)
    p.paint(dilate(glass, p.units(0.05)), color=PLUM, alpha=0.8)
    p.paint(glass, color=np.clip(c * 0.8 + 0.2, 0, 1), alpha=0.9)
    p.paint(p.mask(rounded(0.5, 0.36, 0.2, 8, cy=-0.72)), color=np.clip(c * 1.1 + 0.1, 0, 1), alpha=0.6)
    shine(p, -0.42, -1.0, 0.12, 0.3, angle=0.0, alpha=0.8)
    neck = p.mask(rounded(0.2, 0.12, 0.05, 4, cy=-1.47))
    gold(p, neck, radius=0.05, line=0.03)
    cap = p.mask(rounded(0.38, 0.26, 0.12, 6, cy=-1.8))
    gold(p, cap, radius=0.12, line=0.03)
    return p


def vase(w=150, h=230):
    """A vase of pink and white flowers."""
    p = Piece("vase", w, h, (w / 2, h), w / 2)
    rng = np.random.default_rng(4)
    for k in range(9):
        a = -math.pi / 2 + rng.uniform(-0.8, 0.8)
        L = rng.uniform(1.0, 1.7)
        x, y = math.cos(a) * L * 0.6, -0.9 + math.sin(a) * L
        p.stroke([(0.0, -0.8), (x, y)], 0.03, color=hexc("#3FAE6B"))
        col = [hexc("#FF7EC8"), hexc("#FFFFFF"), hexc("#FFB3D6"), hexc("#FFD23F")][k % 4]
        for j in range(6):
            pa = j * math.pi / 3 + k
            pm = p.mask(ellipse_pts(x + math.cos(pa) * 0.11, y + math.sin(pa) * 0.11, 0.1, 0.1, 16))
            st.solid(p, pm, col, form=st.dome(p, pm, 0.05), line=0.015, line_color=st.deeper(col, 0.5))
        gold(p, p.circle_mask(x, y, 0.07), radius=0.04, line=0.01)
    body = p.mask(catmull([(-0.3, -0.9), (0.3, -0.9), (0.5, -0.45), (0.36, 0.0), (-0.36, 0.0), (-0.5, -0.45)], True, 8))
    st.solid(p, body, hexc("#B9E7FF"), form=st.cylinder(body, depth=0.7), spec=0.5, line=0.025, line_color=PLUM)
    return p


def bag(color, w=120, h=120):
    p = Piece("bag", w, h, (w / 2, h / 2), w / 2)
    strap = np.clip(p.mask(ellipse_pts(0, -0.1, 0.46, 0.52, 32)) - p.mask(ellipse_pts(0, -0.1, 0.36, 0.44, 32)), 0, 1)
    strap *= (p.grid()[1] < -0.05)
    gold(p, strap, radius=0.03, line=0.015)
    body = p.mask(rounded(0.7, 0.42, 0.18, 8, cy=0.36))
    st.solid(p, body, color, form=st.dome(p, body, 0.18), spec=0.5, shininess=20, line=0.025, line_color=st.deeper(color, 0.6))
    gold(p, p.circle_mask(0, 0.2, 0.08), radius=0.03, line=0.012)
    return p


def plant(w=300, h=440):
    """A potted plant with round glossy leaves."""
    p = Piece("plant", w, h, (w / 2, h * 0.72), w / 2)
    rng = np.random.default_rng(7)
    leaves = []
    for k in range(17):
        a = -math.pi / 2 + rng.uniform(-1.25, 1.25)
        L = rng.uniform(0.6, 1.35)
        x, y = math.cos(a) * L * 0.85, -0.2 + math.sin(a) * L
        leaves.append((x, y, rng.uniform(0.16, 0.26), a))
    for x, y, r, a in sorted(leaves, key=lambda q: q[1]):
        p.stroke([(0.0, 0.0), (x * 0.9, y * 0.9)], 0.025, color=hexc("#3E8E5A"))
        m = p.mask(rotate(ellipse_pts(x, y, r * 1.25, r * 0.85, 32), a + math.pi / 2, x, y))
        col = hexc("#58C27C") if rng.uniform() < 0.5 else hexc("#3FAE6B")
        st.solid(p, m, col, form=st.dome(p, m, r * 0.6), spec=0.4, shininess=18, line=0.012, line_color=hexc("#22573A"))
        p.stroke([(x - math.cos(a) * r * 0.9, y - math.sin(a) * r * 0.9), (x + math.cos(a) * r * 0.9, y + math.sin(a) * r * 0.9)],
                 0.012, color=hexc("#2E7A4C"))
    pot = p.mask([(-0.46, 0.0), (0.46, 0.0), (0.36, 0.56), (-0.36, 0.56)])
    st.solid(p, pot, hexc("#FFB3D6"), form=st.cylinder(pot, depth=0.6), line=0.015, line_color=PLUM)
    rim = p.mask(rounded(0.52, 0.07, 0.04, 4, cy=0.02))
    gold(p, rim, radius=0.03, line=0.012)
    return p


def lamp(w=200, h=260):
    """A pendant lamp: a gold dome on a cord, its light glowing under it."""
    p = Piece("lamp", w, h, (w / 2, 0), w / 2)
    p.stroke([(0, 0.0), (0, 1.3)], 0.025, color=GOLD_DEEP)
    X, Y = p.grid()
    glow = np.clip(1 - np.hypot(X / 0.9, (Y - 1.95) / 0.6), 0, 1) ** 1.6
    p.paint(glow, color=(1.0, 0.93, 0.75), alpha=0.85)
    dome = p.mask(catmull([(-0.62, 1.88), (-0.5, 1.6), (-0.2, 1.36), (0.2, 1.36), (0.5, 1.6), (0.62, 1.88)], True, 10))
    gold(p, dome, radius=0.12, line=0.02)
    p.paint(p.mask(ellipse_pts(0, 1.88, 0.42, 0.08, 32)), color=(1.0, 0.98, 0.86))
    return p


def composite(canvas, piece, x, y):
    """Paints a drawn Piece onto an RGB float canvas (HxWx3) with its origin at canvas pixel (x, y)."""
    img, _ = piece.image()
    a = img[..., 3:4].astype(np.float32) / 255
    rgb = img[..., :3].astype(np.float32) / 255
    ox, oy = piece.origin
    x0, y0 = int(round(x - ox)), int(round(y - oy))
    h, w = img.shape[:2]
    H, W = canvas.shape[:2]
    cx0, cy0, cx1, cy1 = max(0, x0), max(0, y0), min(W, x0 + w), min(H, y0 + h)
    if cx1 <= cx0 or cy1 <= cy0:
        return
    sx0, sy0 = cx0 - x0, cy0 - y0
    sub_a = a[sy0:sy0 + cy1 - cy0, sx0:sx0 + cx1 - cx0]
    sub = rgb[sy0:sy0 + cy1 - cy0, sx0:sx0 + cx1 - cx0]
    canvas[cy0:cy1, cx0:cx1] = sub * sub_a + canvas[cy0:cy1, cx0:cx1] * (1 - sub_a)


def boutique(width=1920, height=1080):
    """The boutique the doll poses in while nobody stands in front of the camera: a blush-pink striped wall, an arched
    alcove glowing behind her, a gold rail of dresses on the left, shelves of shoes, bags and hat boxes on the right, a
    plant, pendant lamps, a polished floor and the round pedestal she stands on (her feet at y ~1010)."""
    ys, xs = np.mgrid[0:height, 0:width].astype(np.float32)
    floor_y = 836
    # the wall: cream and blush stripes, lighter round the middle, a little darker at the edges
    stripe = (np.sin(xs / 34.0 * math.pi) > 0).astype(np.float32)
    stripe = blur(stripe, 1.2)
    wall = np.asarray(hexc("#FDE7EF"), np.float32) * (1 - stripe[..., None]) + np.asarray(hexc("#F9D9E6"), np.float32) * stripe[..., None]
    light = np.exp(-(((xs - 960) / 760) ** 2 + ((ys - 380) / 620) ** 2))[..., None]
    wall = wall * (0.86 + 0.18 * light)
    # tiny gold dots on the cream stripes
    dots = ((((xs + 17) % 68) - 34) ** 2 + (((ys + 30) % 68) - 34) ** 2 < 5.5).astype(np.float32) * (1 - stripe)
    wall = wall * (1 - 0.6 * dots[..., None]) + np.asarray(GOLD, np.float32) * 0.6 * dots[..., None]
    img = wall.copy()
    # wainscoting under a chair rail
    wain = (ys > 690) & (ys < floor_y)
    img[wain] = np.asarray(hexc("#FFF6F2"), np.float32) * (0.9 + 0.1 * light[wain])
    for x0 in range(70, width, 300):
        panel = (xs > x0) & (xs < x0 + 230) & (ys > 712) & (ys < floor_y - 22)
        img[panel] = img[panel] * 0.93 + np.asarray(hexc("#F7D9E6"), np.float32) * 0.07
        edge = panel & ((np.abs(xs - x0) < 2) | (np.abs(xs - x0 - 230) < 2) | (np.abs(ys - 712) < 2) | (np.abs(ys - floor_y + 22) < 2))
        img[edge] = np.asarray(hexc("#E9B9CE"), np.float32)
    rail = (ys > 680) & (ys < 696)
    img[rail] = np.asarray(GOLD, np.float32) * (0.85 + 0.15 * np.cos((ys[rail] - 688) / 8 * math.pi / 2)[..., None])
    # the floor: polished blush marble with soft reflections, darker toward the front
    fl = ys >= floor_y
    t = np.clip((ys - floor_y) / (height - floor_y), 0, 1)
    floor = np.asarray(hexc("#F1C9D8"), np.float32) * (1 - 0.25 * t[..., None]) + np.asarray(hexc("#D9A3BF"), np.float32) * 0.25 * t[..., None]
    veins = np.clip(np.sin(xs / 140 + np.sin(ys / 37) * 2.0) * np.sin(ys / 19 + xs / 300), 0, 1) ** 8
    floor = floor * (1 - 0.08 * veins[..., None])
    img[fl] = floor[fl]
    img[(ys >= floor_y) & (ys < floor_y + 6)] = np.asarray(hexc("#E4B1C7"), np.float32)
    # the arched alcove behind the doll
    ax, aw, top, bottom = 960, 390, 176, floor_y
    inside = ((np.abs(xs - ax) < aw) & (ys > top + aw) & (ys < bottom)) | (np.hypot(xs - ax, ys - (top + aw)) < aw) & (ys <= top + aw)
    deep = np.asarray(hexc("#E6C2F2"), np.float32) * (0.82 + 0.3 * np.exp(-(((xs - ax) / 300) ** 2 + ((ys - 520) / 360) ** 2)))[..., None]
    img[inside] = deep[inside]
    halo = np.exp(-(((xs - ax) / 260) ** 2 + ((ys - 470) / 330) ** 2))[..., None]
    img = img * (1 - 0.35 * halo * inside[..., None]) + np.asarray(hexc("#FFF4FA"), np.float32) * 0.35 * halo * inside[..., None]
    mold_out = ((np.abs(xs - ax) < aw + 26) & (ys > top + aw) & (ys < bottom)) | (np.hypot(xs - ax, ys - (top + aw)) < aw + 26) & (ys <= top + aw)
    molding = mold_out & ~inside
    img[molding] = np.asarray(hexc("#FFFAF8"), np.float32)
    inner_line = mold_out & ~((np.abs(xs - ax) < aw + 8) & (ys > top + aw) | (np.hypot(xs - ax, ys - (top + aw)) < aw + 8) & (ys <= top + aw))
    img[molding & ~inner_line] = np.asarray(GOLD, np.float32) * 0.95
    canvas = np.clip(img, 0, 1).astype(np.float32)
    # soft shadow of the alcove's molding on the wall
    sh = blur(mold_out.astype(np.float32), 14)
    canvas = canvas * (1 - 0.12 * (sh * (1 - mold_out))[..., None])

    # the floor: a soft shade where it meets the wall, the alcove's glow reflected in it
    junction = np.exp(-np.clip(ys - floor_y, 0, None) / 18.0) * (ys >= floor_y)
    canvas = canvas * (1 - 0.18 * junction[..., None])
    refl_y = 2 * floor_y - ys
    refl = (((np.abs(xs - ax) < aw) & (refl_y > top + aw)) | (np.hypot(xs - ax, refl_y - (top + aw)) < aw)) & (ys > floor_y)
    fade = np.clip(1 - (ys - floor_y) / 160.0, 0, 1) ** 1.5
    refl_soft = blur((refl * fade).astype(np.float32), 26)
    canvas = canvas + refl_soft[..., None] * 0.07 * np.asarray(hexc("#FFF0FA"), np.float32)
    # sheer curtains gathered at the alcove's sides by gold tiebacks
    for side in (-1, 1):
        x_edge = ax + side * aw
        tie_y = 560.0
        yy = np.clip(ys, top, floor_y)
        width = np.where(yy < tie_y, 150 - 100 * np.clip((yy - top) / (tie_y - top), 0, 1) ** 0.8, 50 + 95 * np.clip((yy - tie_y) / (floor_y - tie_y), 0, 1) ** 0.7)
        dist_in = (x_edge - xs) * side   # how far inside the alcove from its side
        curtain = inside & (dist_in >= 0) & (dist_in < width)
        folds = 0.5 + 0.5 * np.sin(dist_in / np.maximum(width, 1) * 9.5 + yy / 90.0)
        col = np.asarray(hexc("#FFD6EA"), np.float32) * (0.82 + 0.25 * folds[..., None])
        a = (0.62 * curtain.astype(np.float32))
        a = blur(a.astype(np.float32), 1.0)[..., None]
        canvas = canvas * (1 - a) + col * a
        tie = (np.hypot((xs - (x_edge - side * 52)) / 30, (ys - tie_y) / 11) < 1)
        canvas[tie] = np.asarray(GOLD, np.float32) * 0.95
        canvas[(np.hypot((xs - (x_edge - side * 52)) / 30, (ys - tie_y) / 11) < 0.55)] = np.asarray(GOLD_PALE, np.float32)
    # string lights along the alcove's arch
    pts = []
    for a_deg in np.linspace(196, 344, 15):
        a = math.radians(a_deg)
        pts.append((ax + math.cos(a) * (aw - 46), top + aw + math.sin(a) * (aw - 46) + 10))
    wire = np.zeros_like(xs)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        for t in np.linspace(0, 1, 30):
            x = x0 + (x1 - x0) * t
            y = y0 + (y1 - y0) * t + 14 * math.sin(math.pi * t)
            wire = np.maximum(wire, np.exp(-((xs - x) ** 2 + (ys - y) ** 2) / 3.0) * ((np.abs(xs - x) < 6) & (np.abs(ys - y) < 6)))
    canvas = canvas * (1 - 0.5 * wire[..., None]) + np.asarray(GOLD_DEEP, np.float32) * 0.5 * wire[..., None]
    for k, (x, y) in enumerate(pts):
        g = np.exp(-((xs - x) ** 2 + (ys - y - 9) ** 2) / (2 * 16.0 ** 2))[..., None]
        canvas = canvas + g * 0.55 * np.asarray((1.0, 0.86, 0.6), np.float32)
        bulb_m = np.hypot(xs - x, ys - y - 9) < 6.5
        canvas[bulb_m] = np.asarray((1.0, 0.98, 0.9), np.float32)
    canvas = np.clip(canvas, 0, 1)

    # the rail of dresses on the left
    rail_y = 238
    pole = ((xs > 40) & (xs < 470) & (np.abs(ys - rail_y) < 7))
    canvas[pole] = np.asarray(GOLD, np.float32) * (0.9 + 0.2 * np.cos((ys[pole] - rail_y) / 7 * math.pi / 2))[..., None]
    for x in (52, 458):
        post = (np.abs(xs - x) < 8) & (ys > rail_y) & (ys < floor_y + 40)
        canvas[post] = np.asarray(GOLD, np.float32) * 0.85
    for x, kind, col in ((126, "coat", hexc("#FF9F6E")), (210, "gown", hexc("#FF7EC8")), (296, "tutu", hexc("#B08CFF")),
                         (390, "sundress", hexc("#63D6A6"))):
        composite(canvas, garment(kind, col), x, rail_y - 8)
    for x, w_ in ((52, 40), (458, 40), (150, 120), (330, 120), (1744, 110)):
        sh = np.exp(-(((xs - x) / w_) ** 2 + ((ys - (floor_y + 40 if w_ == 40 else floor_y + 168)) / 14.0) ** 2))
        canvas = canvas * (1 - 0.3 * sh[..., None])
    for x, col, stripes in ((150, hexc("#FFC2DC"), True), (330, hexc("#C9B7FF"), False)):
        composite(canvas, hatbox(col, stripes), x, floor_y + 92)
    # shelves on the right
    for y in (300, 486, 672):
        shelf = (xs > 1470) & (xs < 1878) & (ys > y) & (ys < y + 16)
        canvas[shelf] = np.asarray(hexc("#FFFFFF"), np.float32) * 0.97
        under = (xs > 1470) & (xs < 1878) & (ys >= y + 16) & (ys < y + 30)
        canvas[under] = canvas[under] * 0.9
        canvas[(xs > 1470) & (xs < 1878) & (ys > y + 14) & (ys < y + 17)] = np.asarray(GOLD, np.float32)
    composite(canvas, sweaters([hexc("#FF9AD5"), hexc("#FFFFFF"), hexc("#B08CFF")]), 1560, 300)
    composite(canvas, perfume(hexc("#FF7EC8")), 1672, 300)
    composite(canvas, perfume(hexc("#B08CFF"), 60, 90), 1724, 300)
    composite(canvas, vase(), 1810, 300)
    composite(canvas, bag(hexc("#FFC93C")), 1572, 432)
    composite(canvas, bag(hexc("#6EC3FF")), 1696, 436)
    composite(canvas, hatbox(hexc("#FF9AD5"), True, 170, 136), 1806, 452)
    composite(canvas, sweaters([hexc("#63D6A6"), hexc("#FFD23F")]), 1578, 672)
    composite(canvas, bag(hexc("#FF6B5A")), 1770, 622)
    composite(canvas, plant(), 1744, floor_y + 74)
    # lamps
    composite(canvas, lamp(), 300, 0)
    composite(canvas, lamp(), 1640, 0)
    pool = np.exp(-(((xs - 960) / 560) ** 2 + ((ys - 1010) / 110) ** 2))[..., None]
    canvas = canvas + pool * 0.08 * np.asarray((1.0, 0.95, 0.85), np.float32)
    # the pedestal and its rug, under the doll's feet
    ped = np.hypot((xs - 960) / 330, (ys - 1012) / 62) < 1
    rim = np.hypot((xs - 960) / 330, (ys - 1012) / 62) < 1.08
    rug = np.hypot((xs - 960) / 470, (ys - 1020) / 92) < 1
    scallop = np.hypot((xs - 960) / 490, (ys - 1020) / 98) < 1 + 0.03 * np.sin(np.arctan2(ys - 1020, xs - 960) * 26)
    canvas[scallop] = np.asarray(hexc("#FFB6D4"), np.float32) * 0.95
    canvas[rug] = np.asarray(hexc("#FF9CC7"), np.float32) * 0.98
    canvas[rim] = np.asarray(GOLD, np.float32) * 0.9
    top_t = np.clip((ys - 950) / 124, 0, 1)
    canvas[ped] = (np.asarray(hexc("#FFFFFF"), np.float32) * (1 - 0.12 * top_t[..., None]))[ped]
    # a warm light from above onto the doll, a vignette at the edges
    spot = np.exp(-(((xs - 960) / 420) ** 2 + ((ys - 560) / 520) ** 2))[..., None]
    canvas = canvas * (0.9 + 0.12 * spot)
    vig = np.clip(np.hypot((xs - 960) / 1150, (ys - 520) / 760), 0, 1) ** 2.2
    canvas = canvas * (1 - 0.32 * vig[..., None]) + np.asarray(hexc("#5E3A72"), np.float32) * 0.1 * vig[..., None]
    return np.clip(canvas, 0, 1)


def stage_backdrop(width=1920, height=1080, seed=3):
    """The runway's stage (the room round the player on the runway, and what the mirror shows there): a dark theatre,
    rose velvet drapes far behind, blurred lights twinkling, a glossy catwalk running toward the audience with lights
    along its edges, a pool of light where the model stands."""
    ys, xs = np.mgrid[0:height, 0:width].astype(np.float32)
    rng = np.random.default_rng(seed)
    t = (ys / height)[..., None]
    img = np.asarray(hexc("#1C0B33"), np.float32) * (1 - t) + np.asarray(hexc("#3E1656"), np.float32) * t
    # the drapes: soft vertical folds in deep rose, darker toward the top
    folds = 0.5 + 0.5 * np.sin(xs / 38.0 + 0.6 * np.sin(ys / 170.0))
    drape = np.asarray(hexc("#7A1048"), np.float32) * (0.35 + 0.45 * folds[..., None] ** 1.5)
    k = np.clip((ys - 40) / 700, 0, 1)[..., None] * 0.65
    img = img * (1 - k) + drape * k
    # blurred lights (bokeh) in the upper half
    bokeh = np.zeros((height, width), np.float32)
    col = np.zeros((height, width, 3), np.float32)
    for _ in range(70):
        x, y = rng.uniform(0, width), rng.uniform(30, 640)
        r = rng.uniform(10, 34)
        c = np.asarray(hexc(["#FF7EC8", "#FFC93C", "#B08CFF", "#FFFFFF", "#FF9BCB"][rng.integers(5)]), np.float32)
        x0, x1, y0, y1 = int(max(0, x - r - 2)), int(min(width, x + r + 2)), int(max(0, y - r - 2)), int(min(height, y + r + 2))
        d = np.hypot(xs[y0:y1, x0:x1] - x, ys[y0:y1, x0:x1] - y)
        disc = np.clip((r - d) / 2.5, 0, 1) * (0.55 + 0.45 * np.clip(d / r, 0, 1))
        a = disc * rng.uniform(0.18, 0.45)
        bokeh[y0:y1, x0:x1] = np.maximum(bokeh[y0:y1, x0:x1], a)
        col[y0:y1, x0:x1] = np.where(a[..., None] > 0.01, c, col[y0:y1, x0:x1])
    img = img + col * bokeh[..., None]
    # the catwalk: from the stage's back (y 700) to the front, widening; glossy, light strips along its edges
    top_y, bot_y = 700.0, float(height)
    u = np.clip((ys - top_y) / (bot_y - top_y), 0, 1)
    half = 130 + 470 * u
    on = (ys >= top_y) & (np.abs(xs - 960) < half)
    walk = np.asarray(hexc("#F5D3E6"), np.float32) * (0.55 + 0.45 * u[..., None]) * (0.85 + 0.15 * np.cos((xs - 960) / np.maximum(half, 1) * 1.4))[..., None]
    img[on] = walk[on]
    edge = (ys >= top_y) & (np.abs(np.abs(xs - 960) - half) < 6 + 4 * u)
    img[edge] = np.asarray(hexc("#FFE9A6"), np.float32)
    for i in range(14):
        v = (i + 0.5) / 14
        y = top_y + (bot_y - top_y) * v ** 1.6
        h = 130 + 470 * ((y - top_y) / (bot_y - top_y))
        for side in (-1, 1):
            x = 960 + side * h
            g = np.exp(-((xs - x) ** 2 + (ys - y) ** 2) / (2 * (5 + 9 * v) ** 2))
            img = img + g[..., None] * np.asarray((1.0, 0.85, 0.5), np.float32) * 0.9
    # a pool of light where the model stands, a soft beam falling on it
    pool = np.exp(-(((xs - 960) / 300) ** 2 + ((ys - 880) / 90) ** 2))
    beam = np.exp(-((xs - 960) / (120 + 0.35 * ys)) ** 2) * np.clip(ys / 900, 0, 1)
    img = img + (0.35 * pool + 0.12 * beam)[..., None] * np.asarray((1.0, 0.92, 0.85), np.float32)
    vig = np.clip(np.hypot((xs - 960) / 1100, (ys - 560) / 720), 0, 1) ** 2
    img = img * (1 - 0.45 * vig[..., None])
    return np.clip(img, 0, 1)


# ---------------------------------------------------------------------------------------------------- the show

class ImageCell:
    """A finished picture (composited with numpy) in the sheet's pipeline (like a Piece's image())."""

    def __init__(self, name, rgba):
        self.name, self.rgba = name, rgba

    def image(self):
        return self.rgba, None


def paste(dst, src, cx, cy, scale=1.0):
    """Alpha-composites the RGBA uint8 picture src, centred at (cx, cy) and scaled, onto the RGBA uint8 dst."""
    s = src.astype(np.float32) / 255
    if scale != 1.0:
        s = cv2.resize(s, (max(1, int(src.shape[1] * scale)), max(1, int(src.shape[0] * scale))), interpolation=cv2.INTER_AREA)
    d = dst.astype(np.float32) / 255
    h, w = s.shape[:2]
    x0, y0 = int(round(cx - w / 2)), int(round(cy - h / 2))
    X0, Y0, X1, Y1 = max(0, x0), max(0, y0), min(d.shape[1], x0 + w), min(d.shape[0], y0 + h)
    if X1 <= X0 or Y1 <= Y0:
        return dst
    sub = s[Y0 - y0:Y1 - y0, X0 - x0:X1 - x0]
    a = sub[..., 3:4]
    da = d[Y0:Y1, X0:X1, 3:4]
    out_a = a + da * (1 - a)
    d[Y0:Y1, X0:X1, :3] = (sub[..., :3] * a + d[Y0:Y1, X0:X1, :3] * da * (1 - a)) / np.maximum(out_a, 1e-5)
    d[Y0:Y1, X0:X1, 3:4] = out_a
    dst[:] = (np.clip(d, 0, 1) * 255 + 0.5).astype(np.uint8)
    return dst


THEME_STYLE = {   # a theme card's colours: top, bottom, its little pattern
    "princess": ("#FFD3EA", "#FF7EC8", "#FFFFFF"),
    "fairy": ("#D6F8EA", "#4FCB95", "#FFFFFF"),
    "mermaid": ("#C6F4F6", "#22B8C4", "#FFFFFF"),
    "hero": ("#FF9C9C", "#D9263E", "#FFD23F"),
    "summer": ("#FFF0B0", "#FF9F1C", "#FFFFFF"),
    "winter": ("#EEF7FF", "#62B4F5", "#FFFFFF"),
    "party": ("#E2CFFF", "#7348D8", "#FFD23F"),
}


def theme_card(name):
    """A theme's card (the show's roulette and the banner): its colours, a pattern of little stars, rays behind its
    picture, a gold edge, a cream band at the foot for its name (the game writes it)."""
    import ui_art
    w, h = 220, 296
    p = Piece("card_" + name, w, h, (w / 2, h / 2), w / 2)
    top, bottom, pat = (np.asarray(hexc(c), np.float32) for c in THEME_STYLE[name])
    outer = p.mask(rounded(0.96, 1.3, 0.2, 8))
    drop_shadow(p, outer, dy=0.05, soft=0.04, alpha=0.4)
    gold(p, outer, radius=0.06, line=0.035)
    inner = p.mask(rounded(0.86, 1.2, 0.13, 8))
    X, Y = p.grid()
    t = np.clip((Y + 1.2) / 2.4, 0, 1)[..., None]
    p.paint(inner, color=top * (1 - t) + bottom * t)
    for k in range(14):
        a = 2 * math.pi * k / 14
        ray = p.mask([(0, -0.3), (math.cos(a - 0.1) * 2.5, -0.3 + math.sin(a - 0.1) * 2.5),
                      (math.cos(a + 0.1) * 2.5, -0.3 + math.sin(a + 0.1) * 2.5)])
        p.paint(ray * inner, color=WHITE, alpha=0.16)
    for j in range(6):
        for i in range(4):
            x, y = -0.66 + i * 0.44 + (0.22 if j % 2 else 0), -1.0 + j * 0.4
            p.paint(p.mask(star_pts(x, y, 0.055, 0.45, 5)) * inner, color=pat, alpha=0.35)
    band = p.mask(rounded(0.86, 0.2, 0.06, 6, cy=0.98))
    p.paint(band * inner, color=CREAM)
    p.paint(np.clip(band - p.mask(rounded(0.86, 0.17, 0.05, 6, cy=1.01)), 0, 1) * inner, color=GOLD, alpha=0.9)
    img = p.image()[0].copy()
    icon = ui_art.theme_icon(name, ui_art.THEMES[name]).image()[0]
    paste(img, icon, w / 2, h * 0.4, 1.12)
    return ImageCell("card_" + name, img)


def card_back():
    """The back of a theme card (the roulette's cards before they turn): plum with a gold star."""
    w, h = 220, 296
    p = Piece("card_back", w, h, (w / 2, h / 2), w / 2)
    outer = p.mask(rounded(0.96, 1.3, 0.2, 8))
    gold(p, outer, radius=0.06, line=0.035)
    inner = p.mask(rounded(0.86, 1.2, 0.13, 8))
    X, Y = p.grid()
    t = np.clip((Y + 1.2) / 2.4, 0, 1)[..., None]
    p.paint(inner, color=np.asarray(hexc("#5B2A86"), np.float32) * (1 - t) + np.asarray(hexc("#2B1550"), np.float32) * t)
    for j in range(7):
        for i in range(5):
            x, y = -0.7 + i * 0.35 + (0.17 if j % 2 else 0), -1.05 + j * 0.35
            p.paint(p.mask(star_pts(x, y, 0.04, 0.45, 4, rot=0)) * inner, color=GOLD_PALE, alpha=0.3)
    s = p.mask(star_pts(0, 0.0, 0.5, 0.5, 5, round_=1))
    gold(p, s, radius=0.15, line=0.03)
    p.paint(p.mask(ellipse_pts(0, 0, 0.66, 0.66, 48)) - p.mask(ellipse_pts(0, 0, 0.6, 0.6, 48)), color=GOLD, alpha=0.8)
    return p


def stopwatch():
    """The dressing time's stopwatch: a pink case, a gold crown and button, a white face (the game writes the seconds
    and draws its hand)."""
    p = cell("stopwatch", 208, 232)
    case = p.circle_mask(0, 0.1, 0.86)
    drop_shadow(p, case, dy=0.05, soft=0.04, alpha=0.4)
    crown = p.mask(rounded(0.16, 0.12, 0.05, 4, cy=-0.86))
    gold(p, crown, radius=0.05, line=0.03)
    stem = p.mask(rounded(0.08, 0.1, 0.03, 4, cy=-0.72))
    gold(p, stem, radius=0.03, line=0.025)
    for side in (-1, 1):
        btn = p.mask(rotate(rounded(0.09, 0.07, 0.03, 4, cx=0.62 * side, cy=-0.58), 0.6 * side, 0.62 * side, -0.58))
        gold(p, btn, radius=0.03, line=0.025)
    enamel(p, case, PINK, radius=0.16, line=0.035, line_color=PLUM)
    face = p.circle_mask(0, 0.1, 0.66)
    gold(p, dilate(face, p.units(0.05)), radius=0.04, line=0.0)
    X, Y = p.grid()
    r = np.hypot(X, Y - 0.1)
    p.paint(face, color=np.dstack([np.clip(1.0 - 0.06 * r, 0, 1)] * 3))
    for k in range(12):
        a = 2 * math.pi * k / 12
        x0, y0 = math.sin(a) * 0.56, 0.1 - math.cos(a) * 0.56
        x1, y1 = math.sin(a) * 0.5, 0.1 - math.cos(a) * 0.5
        p.stroke([(x0, y0), (x1, y1)], 0.035 if k % 3 == 0 else 0.02, color=PLUM)
    shine(p, -0.3, -0.24, 0.2, 0.07, alpha=0.6)
    return p


def curtain():
    """A velvet stage curtain (the left one; the game mirrors it for the right): deep rose folds, a gold fringe on its
    inner edge, gathered by a gold rope with a tassel. Drawn at half size (the game draws it twice as big)."""
    w, h = 220, 560
    p = Piece("curtain", w, h, (0, 0), w)          # units: x 0..1, y 0..2.55
    X, Y = p.grid()
    tie_y = 1.38
    gather = np.exp(-((Y - tie_y) / 0.3) ** 2)
    edge = 0.86 + 0.05 * np.sin(Y * 3.0) - 0.42 * gather + 0.08 * np.clip(Y - tie_y, 0, None)
    edge = np.minimum(edge, 0.98)
    m = (X < edge).astype(np.float32)
    m = blur(m, 2)
    k = X / np.maximum(edge, 0.05)                 # 0 at the wall, 1 at the inner edge
    folds = 0.5 + 0.5 * np.sin(k * 7.5 * math.pi + 0.4 * np.sin(Y * 1.7))
    light = 0.55 + 0.45 * folds ** 1.5
    base = np.asarray(hexc("#B0124E"), np.float32)
    hi = np.asarray(hexc("#FF4F8B"), np.float32)
    col = base[None, None] * (1 - light[..., None]) * 0.75 + hi[None, None] * light[..., None]
    col = col * (0.78 + 0.22 * np.clip(1 - np.abs(Y - 0.9) / 1.6, 0, 1))[..., None]
    p.paint(m, color=np.clip(col, 0, 1))
    fringe = ((X >= edge - 0.06) & (X < edge)).astype(np.float32)
    tassels = (np.sin(Y * 160) > -0.2).astype(np.float32)
    p.paint(blur(fringe * (0.6 + 0.4 * tassels), 1) * m, color=GOLD)
    p.paint(blur(((X >= edge - 0.075) & (X < edge - 0.06)).astype(np.float32), 1) * m, color=GOLD_DEEP)
    # the rope round the gathered curtain, its tassel hanging
    ex = float(np.median(edge[np.abs(Y - tie_y) < 0.02])) if np.any(np.abs(Y - tie_y) < 0.02) else 0.5
    rope = p.line_mask(catmull([(0.0, tie_y - 0.06), (ex * 0.5, tie_y + 0.02), (ex + 0.04, tie_y - 0.02)], False, 8), 0.05)
    gold(p, rope, radius=0.015, line=0.008)
    tas = p.mask(catmull([(ex - 0.02, tie_y), (ex + 0.09, tie_y + 0.06), (ex + 0.12, tie_y + 0.34), (ex - 0.02, tie_y + 0.34),
                          (ex + 0.0, tie_y + 0.06)], True, 8))
    gold(p, tas, radius=0.03, line=0.008)
    gold(p, p.circle_mask(ex + 0.04, tie_y + 0.02, 0.045), radius=0.02, line=0.008)
    return p


def valance():
    """A swag of the stage's top drape (tiled across): rose velvet hanging in a curve, a gold fringe under it."""
    w, h = 256, 150
    p = Piece("valance", w, h, (w / 2, 0), w / 2)    # units: x -1..1, y 0..1.17
    X, Y = p.grid()
    bottom = 0.62 + 0.42 * (1 - X ** 2)
    m = (Y < bottom).astype(np.float32)
    m = blur(m, 2)
    folds = 0.5 + 0.5 * np.cos((Y / np.maximum(bottom, 0.1)) * 5.5 * math.pi)
    base = np.asarray(hexc("#A0104A"), np.float32)
    hi = np.asarray(hexc("#FF5C9E"), np.float32)
    t = (0.35 + 0.65 * folds ** 1.3)[..., None]
    p.paint(m, color=base * (1 - t) * 0.8 + hi * t * 0.95)
    fr = ((Y >= bottom - 0.02) & (Y < bottom + 0.1)).astype(np.float32) * (np.sin(X * 90) > -0.3)
    p.paint(blur(fr.astype(np.float32), 1), color=GOLD)
    p.paint(blur(((Y >= bottom - 0.04) & (Y < bottom - 0.01)).astype(np.float32), 1), color=GOLD_DEEP)
    top = (Y < 0.12).astype(np.float32)
    p.paint(top, color=np.asarray(hexc("#7A0A38"), np.float32))
    p.paint(((Y >= 0.1) & (Y < 0.14)).astype(np.float32), color=GOLD)
    return p


def spot():
    """A spotlight's beam (white, soft; tinted and faint in the game): a cone widening downward."""
    w, h = 160, 560
    p = Piece("spot", w, h, (w / 2, 0), w / 2)
    X, Y = p.grid()                                   # y 0 .. 6.67
    half = 0.08 + 0.13 * Y
    core = np.clip(1 - np.abs(X) / np.maximum(half, 0.01), 0, 1) ** 1.6
    fade = np.clip(Y / 0.6, 0, 1) * np.clip(1 - (Y - 4.5) / 2.1, 0, 1)
    p.paint(core * fade, color=WHITE)
    return p


def audience():
    """The audience's silhouettes along the bottom (tiled): heads and shoulders in deep plum with a rim of stage light,
    cat ears, buns, a bow, a cap, phones held up with their screens glowing."""
    w, h = 1024, 220
    p = Piece("audience", w, h, (0, 0), h / 2)        # units: 110 px; x 0..9.3, y 0..2
    rng = np.random.default_rng(12)
    ink = np.asarray(hexc("#2A1640"), np.float32)
    rim = np.asarray(hexc("#FF9BCB"), np.float32)
    phones = []
    x = 0.25
    k = 0
    while x < 9.3:
        hx, hy = x, 0.95 + rng.uniform(-0.12, 0.12)
        r = rng.uniform(0.32, 0.4)
        body = p.mask(catmull([(hx - 0.75, 2.1), (hx - 0.7, hy + 0.75), (hx - 0.3, hy + 0.45), (hx + 0.3, hy + 0.45),
                               (hx + 0.7, hy + 0.75), (hx + 0.75, 2.1)], True, 8))
        head = p.circle_mask(hx, hy, r)
        extra = np.zeros_like(head)
        kind = k % 6
        if kind == 0:     # cat ears
            for s in (-1, 1):
                extra = np.maximum(extra, p.mask([(hx + s * 0.08, hy - r * 0.7), (hx + s * 0.36, hy - r * 1.35), (hx + s * 0.4, hy - r * 0.4)]))
        elif kind == 1:   # two buns
            for s in (-1, 1):
                extra = np.maximum(extra, p.circle_mask(hx + s * r * 0.8, hy - r * 0.7, r * 0.42))
        elif kind == 2:   # a bow
            extra = p.mask(catmull([(hx + 0.1, hy - r * 0.9), (hx + 0.38, hy - r * 1.4), (hx + 0.5, hy - r * 0.9),
                                    (hx + 0.38, hy - r * 0.55)], True, 6))
        elif kind == 3:   # a cap
            extra = p.mask([(hx - r, hy - r * 0.2), (hx + r * 1.6, hy - r * 0.15), (hx + r * 1.5, hy + 0.02), (hx - r, hy)])
        elif kind == 4:   # a tall bun
            extra = p.circle_mask(hx, hy - r * 1.05, r * 0.45)
        shape = np.clip(body + head + extra, 0, 1)
        p.paint(dilate(shape, p.units(0.03)), color=rim, alpha=0.75)
        p.paint(shape, color=ink)
        if rng.uniform() < 0.35:
            side = rng.choice([-1, 1])
            px_, py_ = hx + side * 0.55, hy - 0.55
            phones.append((px_, py_))
            arm = p.line_mask([(hx + side * 0.45, hy + 0.7), (px_, py_ + 0.18)], 0.16)
            p.paint(dilate(arm, p.units(0.03)), color=rim, alpha=0.75)
            p.paint(arm, color=ink)
        x += rng.uniform(0.85, 1.15)
        k += 1
    for px_, py_ in phones:
        ph = p.mask(rounded(0.13, 0.21, 0.04, 4, cx=px_, cy=py_))
        p.paint(dilate(ph, p.units(0.025)), color=ink)
        p.paint(ph, color=hexc("#CFEFFF"))
        p.paint(blur(p.circle_mask(px_, py_, 0.3), p.units(0.1)), color=WHITE, alpha=0.35)
    return p


def flash():
    """A camera's flash in the audience: a white burst with four long rays."""
    p = cell("flash", 128)
    X, Y = p.grid()
    r = np.hypot(X, Y)
    p.paint(np.clip(1 - r, 0, 1) ** 3, color=WHITE)
    p.paint(p.mask(star_pts(0, 0, 0.98, 0.1, 4, rot=0)), color=WHITE, alpha=0.9)
    p.paint(p.mask(star_pts(0, 0, 0.6, 0.12, 4, rot=math.pi / 4)), color=WHITE, alpha=0.6)
    return p


def burst():
    """A sticker burst behind a big word (Bravo!, Bukur!): a gold spiky star, white die-cut edge, a plum line."""
    w, h = 520, 300
    p = Piece("burst", w, h, (w / 2, h / 2), h / 2)
    pts = []
    for k in range(48):
        a = 2 * math.pi * k / 48
        rr = 1.0 if k % 2 == 0 else 0.84
        pts.append((math.cos(a) * rr * 1.65, math.sin(a) * rr * 0.92))
    m = p.mask(pts)
    drop_shadow(p, m, dy=0.06, soft=0.04, alpha=0.4)
    p.paint(dilate(m, p.units(0.05)), color=PLUM)
    p.paint(m, color=WHITE)
    inner = p.mask([(x * 0.93, y * 0.9) for x, y in pts])
    X, Y = p.grid()
    t = np.clip((Y + 0.9) / 1.8, 0, 1)[..., None]
    p.paint(inner, color=np.asarray(hexc("#FFE680"), np.float32) * (1 - t) + np.asarray(hexc("#FFB52E"), np.float32) * t)
    for k in range(24):
        a = 2 * math.pi * k / 24
        ray = p.mask([(0, 0), (math.cos(a - 0.05) * 2, math.sin(a - 0.05) * 2), (math.cos(a + 0.05) * 2, math.sin(a + 0.05) * 2)])
        p.paint(ray * inner, color=WHITE, alpha=0.18)
    return p


def pose_card():
    """The card a runway pose is shown on: a deep violet gradient in a gold frame, a spotlight glow in its middle."""
    w, h = 260, 330
    p = Piece("pose_card", w, h, (w / 2, h / 2), w / 2)
    outer = p.mask(rounded(0.97, 1.24, 0.2, 8))
    drop_shadow(p, outer, dy=0.05, soft=0.05, alpha=0.45, color=(0.05, 0.02, 0.1))
    gold(p, outer, radius=0.06, line=0.035)
    inner = p.mask(rounded(0.88, 1.15, 0.14, 8))
    X, Y = p.grid()
    t = np.clip((Y + 1.15) / 2.3, 0, 1)[..., None]
    p.paint(inner, color=np.asarray(hexc("#6A2FA8"), np.float32) * (1 - t) + np.asarray(hexc("#2A1158"), np.float32) * t)
    glow = np.clip(1 - np.hypot(X / 0.8, (Y + 0.1) / 0.95), 0, 1) ** 1.5
    p.paint(glow * inner, color=hexc("#FF9BD8"), alpha=0.55)
    for k in range(10):
        x, y = -0.7 + 0.15 * k, -1.0 + 0.2 * ((k * 7) % 11)
        twinkle(p, x, y, 0.04 + 0.02 * (k % 3), alpha=0.6)
    return p


POSE_FIGURES = {   # a girl's pictogram: arm (shoulder->elbow->wrist) per side, legs, units of the cell (y down)
    "star": (((-0.62, -0.62), (-0.95, -0.95)), ((0.62, -0.62), (0.95, -0.95)), "apart"),
    "hips": (((-0.48, -0.1), (-0.2, 0.12)), ((0.48, -0.1), (0.2, 0.12)), "together"),
    "heart": (((-0.46, -0.78), (-0.08, -1.02)), ((0.46, -0.78), (0.08, -1.02)), "together"),
    "wave": (((-0.3, -0.02), (-0.34, 0.3)), ((0.52, -0.62), (0.62, -1.02)), "together"),
    "super": (((-0.48, -0.1), (-0.2, 0.12)), ((0.3, -0.72), (0.3, -1.1)), "apart"),
    "plane": (((-0.6, -0.4), (-0.98, -0.4)), ((0.6, -0.4), (0.98, -0.4)), "together"),
}


def pose_figure(name):
    """A runway pose as a pictogram of a girl (Just Dance's cards: one clear silhouette): a round head with a bun, an
    A-line dress, the arms and legs as thick rounded strokes; white with a soft pink glow and a plum line."""
    p = cell("pose2_" + name, 240)
    (le, lw), (re, rw), legs = POSE_FIGURES[name]
    k = 0.82   # the whole figure a little smaller and lower: raised arms and the glow stay inside the cell
    T = lambda q: (q[0] * k, q[1] * k + 0.1)
    le, lw, re, rw = T(le), T(lw), T(re), T(rw)
    ls, rs = T((-0.2, -0.36)), T((0.2, -0.36))
    parts = []
    parts.append(p.line_mask([ls, le, lw], 0.13))
    parts.append(p.line_mask([rs, re, rw], 0.13))
    if legs == "apart":
        parts.append(p.line_mask([T((-0.12, 0.3)), T((-0.34, 0.98))], 0.13))
        parts.append(p.line_mask([T((0.12, 0.3)), T((0.34, 0.98))], 0.13))
    else:
        parts.append(p.line_mask([T((-0.1, 0.3)), T((-0.12, 0.98))], 0.13))
        parts.append(p.line_mask([T((0.1, 0.3)), T((0.12, 0.98))], 0.13))
    dress = p.mask(catmull([T(q) for q in [(0, -0.42), (0.2, -0.4), (0.18, -0.1), (0.42, 0.42), (0, 0.46), (-0.42, 0.42),
                                            (-0.18, -0.1), (-0.2, -0.4)]], True, 8, sharp=(3, 5)))
    hx, hy = T((0, -0.62))
    head = p.circle_mask(hx, hy, 0.2 * k)
    bun = p.circle_mask(*T((0.12, -0.84)), 0.1 * k)
    m = np.clip(sum(parts) + dress + head + bun, 0, 1)
    p.paint(blur(dilate(m, p.units(0.06)), p.units(0.06)), color=hexc("#FF7EC8"), alpha=0.85)
    p.paint(dilate(m, p.units(0.035)), color=PLUM)
    p.paint(m, color=WHITE)
    p.paint(p.mask(catmull([T(q) for q in [(-0.15, -0.08), (0.15, -0.08), (0.36, 0.38), (-0.36, 0.38)]], True, 4)) * dress,
            color=hexc("#FFE0F0"))
    return p


def desk():
    """The judges' desk seen from the front (the judges sit behind it): rose lacquer, a gold trim, three name plaques
    (the game writes the names), stars along its skirt."""
    w, h = 1280, 200
    p = Piece("desk", w, h, (w / 2, 0), h / 2)       # units: 100 px; x -6.4..6.4, y 0..2
    top = p.mask(rounded(6.3, 0.16, 0.08, 6, cy=0.2))
    front = p.mask([(-6.1, 0.3), (6.1, 0.3), (5.9, 1.96), (-5.9, 1.96)])
    drop_shadow(p, front, dy=0.04, soft=0.05, alpha=0.4)
    X, Y = p.grid()
    t = np.clip((Y - 0.3) / 1.66, 0, 1)[..., None]
    body = np.asarray(hexc("#FF6FAE"), np.float32) * (1 - t) + np.asarray(hexc("#C8326F"), np.float32) * t
    p.paint(dilate(front, p.units(0.03)), color=PLUM)
    p.paint(front, color=body)
    for k in range(-5, 6):
        p.paint(p.mask(star_pts(k * 1.05, 1.62, 0.09, 0.45, 5)), color=GOLD_PALE, alpha=0.5)
    trim = p.mask([(-6.1, 0.3), (6.1, 0.3), (6.08, 0.42), (-6.08, 0.42)])
    gold(p, trim, radius=0.04, line=0.015)
    gold(p, top, radius=0.06, line=0.02)
    p.paint(p.mask(rounded(6.2, 0.05, 0.03, 4, cy=0.12)), color=WHITE, alpha=0.5)
    for cx in (-3.6, 0.0, 3.6):
        plaque = p.mask(rounded(1.2, 0.36, 0.14, 6, cx=cx, cy=0.94))
        gold(p, plaque, radius=0.06, line=0.025)
        inner = p.mask(rounded(1.08, 0.26, 0.1, 6, cx=cx, cy=0.94))
        p.paint(inner, color=np.asarray(hexc("#3A1F57"), np.float32))
        shine(p, cx - 0.7, 0.82, 0.3, 0.05, angle=0.0, alpha=0.35)
    return p


def paddle():
    """A judge's score paddle: a cream disc in a gold rim on a stick (the game writes the stars on it)."""
    p = cell("paddle", 176, 280)
    stick = p.line_mask([(0, 0.5), (0, 1.5)], 0.13)
    st.solid(p, stick, hexc("#E2A566"), line=0.02, line_color=GOLD_DEEP)
    disc = p.circle_mask(0, -0.2, 0.92)
    drop_shadow(p, disc, dy=0.04, soft=0.04, alpha=0.35)
    gold(p, disc, radius=0.08, line=0.03)
    face = p.circle_mask(0, -0.2, 0.8)
    X, Y = p.grid()
    p.paint(face, color=np.dstack([np.clip(1.0 - 0.06 * np.hypot(X, Y + 0.2), 0, 1)] * 3) * np.asarray(CREAM, np.float32))
    shine(p, -0.35, -0.6, 0.25, 0.08, alpha=0.6)
    return p


def speech():
    """A speech bubble (nine pieces with a tail below its middle, drawn by the game as a separate piece): cream, plum
    line."""
    S = 96
    p = cell("speech", S)
    m = p.mask(rounded(0.9, 0.84, 0.44, 10))
    drop_shadow(p, m, dy=0.06, soft=0.05, alpha=0.35)
    p.fill(m, color=CREAM, outline=0.045, ink=PLUM)
    return p


def speech_tail():
    p = cell("speech_tail", 64)
    m = p.mask([(-0.5, -1.0), (0.5, -1.0), (-0.1, 0.9)])
    p.paint(dilate(m, p.units(0.09)) * (p.grid()[1] > -0.9), color=PLUM)
    p.paint(m, color=CREAM)
    return p


def cover_paper():
    """The magazine cover's paper (nine pieces, corners of 24 px): white, a soft shadow, a thin gloss."""
    S = 96
    p = cell("paper", S)
    m = p.mask(rounded(0.9, 0.9, 0.1, 6))
    drop_shadow(p, m, dy=0.07, soft=0.06, alpha=0.45, color=(0.05, 0.02, 0.1))
    p.paint(m, color=hexc("#FFFDFB"))
    return p


def logo_white():
    return logo("logo_white", width=768, height=288, fill_top=hexc("#FFFFFF"), fill_bottom=hexc("#FFE3F2"), white_ring=False)


def barcode():
    p = cell("barcode", 128, 80)
    p.paint(p.mask(rounded(0.98, 0.6, 0.05, 4)), color=WHITE)
    rng = np.random.default_rng(3)
    x = -0.8
    while x < 0.8:
        wbar = rng.choice([0.02, 0.035, 0.05])
        p.paint(p.mask([(x, -0.45), (x + wbar, -0.45), (x + wbar, 0.38), (x, 0.38)]), color=PLUM)
        x += wbar + rng.choice([0.02, 0.03, 0.045])
    return p


def gift_box():
    p = cell("gift_box", 240)
    box = p.mask(rounded(0.78, 0.56, 0.1, 6, cy=0.36))
    drop_shadow(p, box, dy=0.05, soft=0.05, alpha=0.4)
    enamel(p, box, hexc("#B08CFF"), radius=0.16, line=0.03, line_color=PLUM)
    v = p.mask([(-0.12, -0.2), (0.12, -0.2), (0.12, 0.92), (-0.12, 0.92)])
    gold(p, v * box, radius=0.05, line=0.0)
    for k in range(6):
        twinkle(p, -0.6 + 0.24 * k, 0.12 + 0.1 * (k % 2), 0.05, alpha=0.7)
    return p


def gift_lid():
    p = cell("gift_lid", 240)
    lid = p.mask(rounded(0.9, 0.2, 0.08, 6, cy=0.24))
    enamel(p, lid, hexc("#C9B0FF"), radius=0.1, line=0.03, line_color=PLUM)
    v = p.mask([(-0.13, 0.0), (0.13, 0.0), (0.13, 0.46), (-0.13, 0.46)])
    gold(p, v * lid, radius=0.04, line=0.0)
    for s in (-1, 1):
        loop = p.mask(catmull([(0.0, 0.04), (0.36 * s, -0.42), (0.7 * s, -0.24), (0.42 * s, 0.04)], True, 10))
        gold(p, loop, radius=0.08, line=0.025)
    gold(p, p.circle_mask(0, 0.02, 0.13), radius=0.06, line=0.02)
    return p


def fabric_swatch(name):
    """A magic fabric as a swatch with pinked edges (rainbow, glitter, gold, galaxy)."""
    p = cell("fabric_" + name, 176)
    pts = []
    for k in range(64):
        a = 2 * math.pi * k / 64
        rr = 0.86 if k % 2 == 0 else 0.8
        pts.append((math.cos(a) * rr, math.sin(a) * rr))
    m = p.mask(pts)
    drop_shadow(p, m, dy=0.05, soft=0.04, alpha=0.4)
    X, Y = p.grid()
    if name == "rainbow":
        hue = (np.arctan2(Y, X) / (2 * math.pi) + 0.5 + 0.25 * np.hypot(X, Y)) % 1.0
        hsv = np.dstack([(hue * 179).astype(np.float32), np.full_like(X, 150), np.full_like(X, 255)]).astype(np.uint8)
        col = cv2.cvtColor(hsv, cv2.COLOR_HSV2RGB).astype(np.float32) / 255
    elif name == "glitter":
        rng = np.random.default_rng(5)
        noise = rng.uniform(0, 1, X.shape) > 0.985
        col = np.dstack([np.full_like(X, c) for c in hexc("#FF8ACB")]) * (0.9 + 0.1 * np.sin(X * 40)[..., None])
        col = np.where(noise[..., None], 1.0, col)
    elif name == "gold":
        t = np.clip((X + Y + 1.6) / 3.2, 0, 1)
        col = np.asarray(hexc("#9A6414"), np.float32) * (1 - t[..., None]) + np.asarray(hexc("#FFE38A"), np.float32) * t[..., None]
        col = col + 0.35 * np.exp(-((X - Y) / 0.2) ** 2)[..., None]
    else:
        col = np.asarray(hexc("#1E1650"), np.float32) * (1 - (0.5 + 0.5 * np.sin(X * 3 + Y * 2))[..., None] * 0.6) + \
              np.asarray(hexc("#7B3FB8"), np.float32) * ((0.5 + 0.5 * np.sin(X * 3 + Y * 2))[..., None] * 0.6)
        rng = np.random.default_rng(9)
        stars = rng.uniform(0, 1, X.shape) > 0.993
        col = np.where(stars[..., None], 1.0, col)
    p.paint(dilate(m, p.units(0.04)), color=PLUM)
    p.paint(m, color=np.clip(col, 0, 1))
    p.paint(np.clip(m - p.mask([(x * 0.86, y * 0.86) for x, y in pts]), 0, 1), color=WHITE, alpha=0.25)
    return p


def white():
    """A block of white (tinted: veils, a flash, a clock's hand)."""
    p = Piece("white", 16, 16, (8, 8), 8)
    p.paint(np.ones((p.H, p.W), np.float32), color=WHITE)
    return p


def polaroid():
    """A polaroid's paper (the photo goes in its window: x 34..446, y 34..266 of 480 x 380, 16:9; the caption under
    it): white, a faint grain, a soft shadow."""
    w, h = 480, 380
    p = Piece("polaroid", w, h, (0, 0), 1.0)          # units = px
    paper = p.mask([(12, 10), (468, 10), (468, 368), (12, 368)])
    drop_shadow(p, paper, dx=4, dy=8, soft=7, alpha=0.4, color=(0.05, 0.02, 0.1))
    X, Y = p.grid()
    grain = 0.985 + 0.015 * np.sin(X * 0.9 + np.sin(Y * 0.7) * 3)
    p.paint(paper, color=np.dstack([grain * 1.0, grain * 0.995, grain * 0.985]))
    window = p.mask([(34, 34), (446, 34), (446, 266), (34, 266)])
    p.paint(dilate(window, 3) - window, color=hexc("#E8E0EA"))
    p.paint(window, color=hexc("#2A1F3A"))
    return p


def album():
    """The photo album (the photos taken fly into it): a pink cover, a heart, gold corners."""
    p = cell("album", 128)
    book = p.mask(rounded(0.7, 0.86, 0.1, 6))
    drop_shadow(p, book, dy=0.06, soft=0.05, alpha=0.4)
    enamel(p, book, hexc("#FF7EC8"), radius=0.14, line=0.04, line_color=PLUM)
    p.paint(p.mask(rounded(0.06, 0.86, 0.03, 4, cx=-0.58)), color=st.deeper(PINK, 0.4))
    hm = p.mask(heart_pts(0.05, -0.05, 0.36))
    enamel(p, hm, hexc("#FFF0F6"), radius=0.08, line=0.03, line_color=PLUM)
    for sx, sy in ((1, -1), (1, 1)):
        gold(p, p.mask([(0.7 * sx, 0.86 * sy), (0.38 * sx, 0.86 * sy), (0.7 * sx, 0.56 * sy)]), radius=0.03, line=0.02)
    return p


def fx_cells():
    """The particles (dress_fx.png, 4 x 2 tiles of 128 px, tinted by each particle's colour: drawn in white and greys so
    the tint keeps their shading): a twinkle, a puffy heart, a butterfly with patterned wings, a soap bubble, a snowflake,
    a puffy star, a curl of confetti ribbon, a soft glow."""
    def tile(name):
        return cell(name, 128)

    s = tile("sparkle")
    s.paint(blur(s.circle_mask(0, 0, 0.36), s.units(0.18)), color=WHITE, alpha=0.8)
    s.paint(s.mask(star_pts(0, 0, 0.94, 0.12, 4, rot=-math.pi / 2)), color=WHITE)
    s.paint(s.mask(star_pts(0, 0, 0.5, 0.16, 4, rot=-math.pi / 4)), color=WHITE, alpha=0.75)
    s.paint(s.circle_mask(0, 0, 0.13), color=WHITE)

    h = tile("heart")
    hm = h.mask(heart_pts(0, 0.04, 0.74))
    h.paint(blur(dilate(hm, h.units(0.06)), h.units(0.08)), color=WHITE, alpha=0.45)
    X, Y = h.grid()
    g = np.clip(0.98 - 0.22 * np.clip((X + Y + 0.4) / 1.6, 0, 1), 0.7, 1.0)
    h.paint(hm, color=np.dstack([g, g, g]))
    h.paint(blur(h.mask(rotate(ellipse_pts(-0.3, -0.22, 0.16, 0.08, 24), -0.7, -0.3, -0.22)), h.units(0.02)), color=WHITE, alpha=0.95)

    b = tile("butterfly")
    for side in (-1, 1):
        up = b.mask(catmull([(0.05 * side, -0.05), (0.5 * side, -0.82), (0.92 * side, -0.55), (0.62 * side, 0.02)], True, 10))
        low = b.mask(catmull([(0.05 * side, 0.03), (0.62 * side, 0.12), (0.6 * side, 0.7), (0.22 * side, 0.56)], True, 10))
        for m, base in ((up, 0.95), (low, 0.85)):
            b.paint(dilate(m, b.units(0.03)), color=(0.45, 0.42, 0.5))
            b.paint(m, color=(base, base, base))
            edge = np.clip(m - erode(m, b.units(0.1)), 0, 1)
            b.paint(edge, color=(0.62, 0.6, 0.66))
        for (x, y, r) in ((0.55, -0.45, 0.1), (0.72, -0.62, 0.05), (0.42, 0.32, 0.07)):
            b.paint(b.circle_mask(x * side, y, r), color=WHITE)
    b.shape(ellipse_pts(0, 0.0, 0.07, 0.44, 24), color=(0.38, 0.34, 0.42), outline=0.0)
    for side in (-1, 1):
        b.stroke([(0.02 * side, -0.38), (0.16 * side, -0.62)], 0.025, color=(0.38, 0.34, 0.42))

    u = tile("bubble")
    X, Y = u.grid()
    r = np.hypot(X, Y)
    disc = u.circle_mask(0, 0, 0.86)
    rim = np.clip(np.exp(-((r - 0.82) / 0.06) ** 2), 0, 1) * (r < 0.92)
    u.paint(disc, color=WHITE, alpha=0.12)
    u.paint(rim, color=WHITE, alpha=0.85)
    u.paint(blur(u.mask(rotate(ellipse_pts(-0.34, -0.4, 0.22, 0.1, 24), -0.7, -0.34, -0.4)), u.units(0.03)), color=WHITE, alpha=0.95)
    u.paint(u.circle_mask(0.38, 0.42, 0.06), color=WHITE, alpha=0.8)

    f = tile("snowflake")
    f.paint(blur(f.circle_mask(0, 0, 0.5), f.units(0.15)), color=WHITE, alpha=0.35)
    for k in range(6):
        a = math.pi / 6 + math.pi * k / 3
        f.stroke([(0, 0), (math.cos(a) * 0.86, math.sin(a) * 0.86)], 0.1, color=WHITE)
        for t2, L in ((0.42, 0.24), (0.66, 0.18)):
            bx, by = math.cos(a) * 0.86 * t2, math.sin(a) * 0.86 * t2
            for sgn in (-1, 1):
                f.stroke([(bx, by), (bx + math.cos(a + sgn * 0.75) * L, by + math.sin(a + sgn * 0.75) * L)], 0.075, color=WHITE)
    f.paint(f.mask(star_pts(0, 0, 0.22, 0.5, 6)), color=WHITE)

    t = tile("star")
    sm = t.mask(star_pts(0, 0.05, 0.84, 0.48, 5, round_=1))
    t.paint(blur(dilate(sm, t.units(0.06)), t.units(0.09)), color=WHITE, alpha=0.5)
    X, Y = t.grid()
    g = np.clip(1.0 - 0.25 * np.clip((X + Y + 0.6) / 1.8, 0, 1), 0.72, 1.0)
    t.paint(sm, color=np.dstack([g, g, g]))
    t.paint(blur(t.mask(rotate(ellipse_pts(-0.22, -0.18, 0.15, 0.07, 20), -0.6, -0.22, -0.18)), t.units(0.02)), color=WHITE)

    c = tile("confetti")
    curl = catmull([(-0.7, -0.2), (-0.3, -0.42), (0.05, -0.08), (0.4, 0.2), (0.72, 0.05)], False, 12)
    cm = c.line_mask(curl, 0.22)
    X, Y = c.grid()
    g = np.clip(0.8 + 0.2 * np.sin(X * 6.0), 0.6, 1.0)
    c.paint(cm, color=np.dstack([g, g, g]))

    return [s, h, b, u, f, t, c, glow_fx()]


def glow_fx():
    g = cell("glow", 128)
    X, Y = g.grid()
    g.paint(np.clip(1 - np.hypot(X, Y), 0, 1) ** 2.2, color=WHITE)
    return g


def show_cells():
    return [theme_card(n) for n in THEME_STYLE] + [card_back(), stopwatch(), curtain(), valance(), spot(), audience(), flash(),
                                                   burst(), pose_card()] + \
           [pose_figure(n) for n in POSE_FIGURES] + [desk(), paddle(), speech(), speech_tail(), cover_paper(), logo_white(),
                                                     barcode(), gift_box(), gift_lid()] + \
           [fabric_swatch(n) for n in ("rainbow", "glitter", "gold", "galaxy")] + [album(), polaroid()]


# ---------------------------------------------------------------------------------------------------- the sheet

def hud_cells():
    cells = [frame_corner("frame_tl", -1, -1), frame_corner("frame_tr", 1, -1), frame_corner("frame_bl", -1, 1),
             frame_corner("frame_br", 1, 1),
             frame_edge("frame_t", True, True), frame_edge("frame_b", True, False), frame_edge("frame_l", False, True),
             frame_edge("frame_r", False, False),
             bulb(), bulb_glow(), strip(), gem_bezel(), gem_dome(), gem_shine(), gem_halo(), cameo(), cameo_worn(),
             star_sticker(), swatch(), ribbon_end("ribbon_l", True), ribbon_end("ribbon_r", False), ribbon_mid(), tag(),
             plate(), charm_magic(), charm_gift(), charm_show(), charm_photo(), charm_clear(), charm_undo(), charm_ready(),
             charm_mirror(), chain(), cursor_star(), dwell_dot(), logo(), white()]
    return cells


def pack(images, width=2048, pad=6):
    """A skyline packer (each picture at the lowest place along the top of what is packed): mixed sizes waste little."""
    order = sorted(images, key=lambda n: (-images[n].shape[0], -images[n].shape[1]))
    sky = [(0, width, 0)]                 # segments (x, width, top y)
    rects = {}
    for name in order:
        h, w = images[name].shape[:2]
        w2, h2 = w + pad, h + pad
        best = None
        for i, (x, _, _) in enumerate(sky):
            if x + w2 > width:
                break
            y, covered, j = 0, 0, i
            while covered < w2 and j < len(sky):
                y = max(y, sky[j][2])
                covered += sky[j][1] if j > i else sky[j][0] + sky[j][1] - x
                j += 1
            if covered < w2:
                continue
            if best is None or y < best[1] or (y == best[1] and x < best[0]):
                best = (x, y)
        x, y = best
        rects[name] = (x, y, w, h)
        # raise the skyline over [x, x + w2)
        new_sky = []
        for sx, sw, sy in sky:
            if sx + sw <= x or sx >= x + w2:
                new_sky.append((sx, sw, sy))
                continue
            if sx < x:
                new_sky.append((sx, x - sx, sy))
            if sx + sw > x + w2:
                new_sky.append((x + w2, sx + sw - (x + w2), sy))
        new_sky.append((x, w2, y + h2))
        new_sky.sort()
        merged = []
        for seg in new_sky:
            if merged and merged[-1][2] == seg[2] and merged[-1][0] + merged[-1][1] == seg[0]:
                merged[-1] = (merged[-1][0], merged[-1][1] + seg[1], seg[2])
            else:
                merged.append(seg)
        sky = merged
    top = max(y + h for x, y, w, h in rects.values())
    return rects, 1 << int(math.ceil(math.log2(top)))


def old_cells():
    """The pieces of ui_art.py's sheet the game still uses (category icons, actions, poses, themes, the glow...)."""
    import ui_art
    cells = []
    for name, f in ui_art.ICONS.items():
        c = ui_art.cell(name, 128)
        f(c)
        cells.append(c)
    cells += [ui_art.theme_icon(n, f) for n, f in ui_art.THEMES.items()]
    cells += [ui_art.judge_cat(), ui_art.judge_bunny(), ui_art.judge_dino(), ui_art.star_full(), ui_art.star_empty(),
              ui_art.glow_cell()]
    return cells


def font(size, bold=True):
    try:
        return ImageFont.truetype("arialbd.ttf" if bold else "arial.ttf", size)
    except OSError:
        return ImageFont.load_default()


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--only", nargs="*", help="draw only these cells into out/only.png (nothing written to the game)")
    ap.add_argument("--boutique", action="store_true", help="only the boutique (written, and previewed)")
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    if args.only:
        names = set(args.only)
        cells = [c for c in hud_cells() + show_cells() + fx_cells() if c.name in names]
        imgs = [c.image()[0] for c in cells]
        h = max(i.shape[0] for i in imgs)
        w = sum(i.shape[1] + 8 for i in imgs)
        sheet = np.zeros((h, w, 4), np.uint8)
        x = 0
        for i in imgs:
            sheet[:i.shape[0], x:x + i.shape[1]] = i
            x += i.shape[1] + 8
        save_preview(sheet, os.path.join(OUT, "only.png"))
        return
    if args.boutique:
        sb = stage_backdrop()
        Image.fromarray((sb * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "stage.png"))
        b = boutique()
        Image.fromarray((b * 255 + 0.5).astype(np.uint8)).save(os.path.join(ART, "boutique.png"))
        Image.fromarray((b * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "boutique.png"))
        return
    import ui_art
    from outfits import load_manifest
    os.makedirs(ART, exist_ok=True)
    sheets = {}
    for sheet_name, cells in (("dress_ui", hud_cells() + old_cells()), ("dress_show", show_cells())):
        images = {c.name: c.image()[0] for c in cells}
        rects, height = pack(images)
        sheet = np.zeros((height, 2048, 4), np.uint8)
        print(f"{sheet_name}: {len(rects)} pictures packed to {max(y + h for x, y, w, h in rects.values())} px")
        for name, (x, y, w, h) in rects.items():
            sheet[y:y + h, x:x + w] = images[name]
        Image.fromarray(sheet, "RGBA").save(os.path.join(ART, sheet_name + ".png"), optimize=True)
        sheets[sheet_name] = (rects, height, sheet)
    manifest = load_manifest(os.path.join(ART, "outfit_atlas.json"))
    thumbs = ui_art.thumbnails(manifest)
    rects, height, sheet = sheets["dress_ui"]
    show_rects, show_height, show_sheet = sheets["dress_show"]
    with open(os.path.join(ART, "dress_ui.json"), "w", encoding="utf-8") as f:
        json.dump({"size": [2048, height], "rects": [{"name": n, "rect": list(r)} for n, r in rects.items()],
                   "showSize": [2048, show_height], "show": [{"name": n, "rect": list(r)} for n, r in show_rects.items()],
                   "thumbSize": [1280, 1280], "thumbs": [{"name": n, "rect": r} for n, r in thumbs.items()]}, f, indent=1)
    fx = fx_cells()
    fx_sheet = np.zeros((256, 512, 4), np.uint8)
    for k, c in enumerate(fx):
        fx_sheet[(k // 4) * 128:(k // 4 + 1) * 128, (k % 4) * 128:(k % 4 + 1) * 128] = c.image()[0]
    Image.fromarray(fx_sheet, "RGBA").save(os.path.join(ART, "dress_fx.png"))
    b = boutique()
    Image.fromarray((b * 255 + 0.5).astype(np.uint8)).save(os.path.join(ART, "boutique.png"))
    sb = stage_backdrop()
    Image.fromarray((sb * 255 + 0.5).astype(np.uint8)).save(os.path.join(ART, "stage.png"))
    print(f"ui 2048 x {height}: {len(rects)} pictures; boutique; thumbnails {len(thumbs)}")
    if args.preview:
        save_preview(sheet, os.path.join(OUT, "hud_sheet.png"))
        save_preview(show_sheet, os.path.join(OUT, "show_sheet.png"))
        save_preview(fx_sheet, os.path.join(OUT, "fx_sheet.png"))
        Image.fromarray((b * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "boutique.png"))
        Image.fromarray((sb * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "stage.png"))


def save_preview(rgba, path, bg=(70, 56, 96)):
    a = rgba[..., 3:4].astype(np.float32) / 255
    comp = rgba[..., :3] * a + np.array(bg, np.float32) * (1 - a)
    Image.fromarray(comp.astype(np.uint8)).save(path)


if __name__ == "__main__":
    main()
