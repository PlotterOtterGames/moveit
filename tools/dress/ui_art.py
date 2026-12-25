"""Vishu!'s white icons (the categories, the actions, a hand): one flat shape each, tinted by the game. hud_art.py packs them into its sheet."""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from draw import WHITE, Piece, catmull, dilate, ellipse_pts, heart_pts, star_pts, sym  # noqa: E402


def cell(name, size=128, units=1.0):
    """A square cell; units -1..1 (times `units`) cover it, y down."""
    return Piece(name, size, size, (size / 2, size / 2), size / 2 / units)


def white(p, pts, outline=0.0, alpha=1.0):
    return p.shape(pts, color=WHITE, outline=outline, ink=(0.2, 0.15, 0.3), alpha=alpha)


def star(p, cx=0.0, cy=0.0, r=0.8):
    """A five-pointed star with softly rounded points."""
    k = r * 0.09
    return dilate(p.mask(star_pts(cx, cy, r - k * 1.4, 0.52, 5)), p.units(k))


def glow_cell(size=128):
    g = cell("glow", size)
    X, Y = g.grid()
    g.paint(np.clip(1 - np.hypot(X, Y), 0, 1) ** 2.2, color=WHITE)
    return g


# ---------------------------------------------------------------------------------------------------- icons

def icon_top(p):
    half = [(0, -0.5), (0.25, -0.6), (0.62, -0.42), (0.85, -0.05), (0.62, 0.08), (0.48, -0.12), (0.45, 0.6), (0, 0.66)]
    white(p, sym(half, sharp=[0, 2, 3, 4, 5, 6, 7]))
    p.shape(sym([(0, -0.5), (0.25, -0.6), (0, -0.28)], sharp=[0, 1, 2]), color=(0.75, 0.72, 0.85), outline=0)


def icon_bottom(p):
    white(p, sym([(0, -0.6), (0.35, -0.6), (0.85, 0.62), (0, 0.7)], sharp=[0, 1, 2, 3]))
    p.shape([(-0.38, -0.6), (0.38, -0.6), (0.4, -0.4), (-0.4, -0.4)], color=(0.75, 0.72, 0.85), outline=0)


def icon_hair(p):
    white(p, catmull([(0, -0.85), (0.55, -0.6), (0.7, 0.0), (0.75, 0.75), (0.35, 0.8), (0.3, 0.0), (0.0, -0.25),
                      (-0.3, 0.0), (-0.35, 0.8), (-0.75, 0.75), (-0.7, 0.0), (-0.55, -0.6)], True, 8))
    p.shape(ellipse_pts(0, 0.12, 0.3, 0.38, 32), color=(0.75, 0.72, 0.85), outline=0)


def icon_crown(p):
    white(p, [(-0.8, 0.5), (-0.85, -0.45), (-0.4, 0.0), (0, -0.7), (0.4, 0.0), (0.85, -0.45), (0.8, 0.5)])
    for x, y in ((-0.85, -0.5), (0, -0.75), (0.85, -0.5)):
        white(p, ellipse_pts(x, y, 0.13, 0.13, 20))


def icon_glasses(p):
    for side in (-1, 1):
        r = np.clip(p.mask(heart_pts(0.42 * side, 0.0, 0.45)) - p.mask(heart_pts(0.42 * side, 0.02, 0.28)), 0, 1)
        p.paint(r, color=WHITE)
    p.stroke([(-0.12, -0.1), (0.12, -0.1)], 0.12, color=WHITE)


def icon_wings(p):
    for side in (-1, 1):
        white(p, catmull([(0.05 * side, 0.0), (0.45 * side, -0.85), (0.95 * side, -0.55), (0.5 * side, 0.05)], True, 8))
        white(p, catmull([(0.05 * side, 0.08), (0.6 * side, 0.2), (0.6 * side, 0.75), (0.2 * side, 0.55)], True, 8))


def icon_wand(p):
    p.stroke([(-0.55, 0.75), (0.2, -0.1)], 0.14, color=WHITE)
    p.paint(star(p, 0.32, -0.3, 0.5), color=WHITE)


def icon_magic(p):
    white(p, star_pts(-0.15, 0.1, 0.62, 0.15, 4, rot=-math.pi / 2))
    white(p, star_pts(0.5, -0.5, 0.32, 0.15, 4, rot=-math.pi / 2))
    white(p, star_pts(0.55, 0.55, 0.22, 0.15, 4, rot=-math.pi / 2))


def icon_dice(p):
    p.paint(dilate(p.mask([(-0.52, -0.52), (0.52, -0.52), (0.52, 0.52), (-0.52, 0.52)]), p.units(0.18)), color=WHITE)
    for x, y in ((-0.35, -0.35), (0.35, 0.35), (0, 0), (0.35, -0.35), (-0.35, 0.35)):
        p.shape(ellipse_pts(x, y, 0.13, 0.13, 20), color=(0.3, 0.22, 0.4), outline=0)


def icon_show(p):
    p.paint(star(p, 0, 0.05, 0.9), color=WHITE)


def icon_photo(p):
    p.paint(dilate(np.maximum(p.mask([(-0.72, -0.34), (0.72, -0.34), (0.72, 0.5), (-0.72, 0.5)]), p.mask([(-0.24, -0.5), (0.24, -0.5), (0.34, -0.3), (-0.34, -0.3)])),
                   p.units(0.13)), color=WHITE)
    p.shape(ellipse_pts(0, 0.08, 0.4, 0.4, 32), color=(0.3, 0.22, 0.4), outline=0)
    p.shape(ellipse_pts(0, 0.08, 0.25, 0.25, 32), color=WHITE, outline=0)


def icon_remove(p):
    p.stroke([(-0.6, -0.6), (0.6, 0.6)], 0.24, color=WHITE)
    p.stroke([(0.6, -0.6), (-0.6, 0.6)], 0.24, color=WHITE)


def icon_undo(p):
    """A curved arrow turning back (undo: the look comes back)."""
    arc = [(math.cos(a) * 0.55 + 0.05, math.sin(a) * 0.5 + 0.12) for a in np.linspace(-math.pi * 0.95, math.pi * 0.55, 18)]
    p.stroke(arc, 0.22, color=WHITE)
    tip = arc[0]
    white(p, [(tip[0] - 0.36, tip[1] - 0.02), (tip[0] + 0.26, tip[1] - 0.34), (tip[0] + 0.2, tip[1] + 0.32)])


def icon_ready(p):
    p.stroke([(-0.65, 0.05), (-0.2, 0.5), (0.7, -0.5)], 0.26, color=WHITE)


def icon_none(p):
    ring = np.clip(p.circle_mask(0, 0, 0.75) - p.circle_mask(0, 0, 0.55), 0, 1)
    p.paint(ring, color=WHITE)
    p.stroke([(-0.5, 0.5), (0.5, -0.5)], 0.18, color=WHITE)


def icon_hand(p):
    """A raised open hand (for 'hold your hand here')."""
    white(p, catmull([(-0.5, 0.85), (-0.55, 0.1), (-0.75, -0.2), (-0.62, -0.32), (-0.4, -0.05), (-0.42, -0.7),
                      (-0.28, -0.78), (-0.18, -0.2), (-0.12, -0.9), (0.04, -0.9), (0.06, -0.2), (0.16, -0.8),
                      (0.32, -0.75), (0.28, -0.12), (0.42, -0.55), (0.56, -0.5), (0.48, 0.2), (0.4, 0.85)], True, 4))


ICONS = {"cat_top": icon_top, "cat_bottom": icon_bottom, "cat_hair": icon_hair, "cat_head": icon_crown,
         "cat_face": icon_glasses, "cat_back": icon_wings, "cat_hand": icon_wand, "act_magic": icon_magic,
         "act_dice": icon_dice, "act_show": icon_show, "act_photo": icon_photo, "act_remove": icon_remove,
         "act_undo": icon_undo, "act_ready": icon_ready, "none": icon_none, "hand": icon_hand}
