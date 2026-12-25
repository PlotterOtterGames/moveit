"""Vishu!'s interface as code (redrawn flat on 2026-12-23): plain paper, one rose, one dark ink, one soft shadow; the clothes are what shines.

Two sheets for the game's HUD batch (one draw call each): the mirror (dress_ui.png: panels, buttons, icons, labels, the pointer, the game's name) and the
show (dress_show.png: the themes' cards, the stopwatch, the curtain, spotlight, audience, flashes, the poses, the judges' desk and paddles, the cover, the
gift box, the magic fabrics), and the particles (dress_fx.png). The rooms and the clothes themselves are made in art/dress (Blender).

    motion-service-py/.venv/Scripts/python tools/dress/hud_art.py [--preview]      writes Assets/Games/Dress/Art and, with --preview, tools/dress/out
    ... --only disc ring card_hero                                                  only these, into out/only.png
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

REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Dress", "Art")
OUT = os.path.join(HERE, "out")

WHITE = (1.0, 1.0, 1.0)
PLUM = INK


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


PAPER, INK_SOFT, ROSE, ROSE_DEEP = hexc("#FBF5EE"), hexc("#4B3A49"), hexc("#D3607F"), hexc("#A94463")
SUN = hexc("#EDBB57")


def soft(p, m, dy=0.05, soften=0.06, alpha=0.24):
    """The one shadow everything has: soft, a little below."""
    drop_shadow(p, m, dy=dy, soft=soften, alpha=alpha, color=INK_SOFT)


def drop_shadow(p, m, dx=0.0, dy=0.04, soft=0.05, alpha=0.35, color=PLUM):
    """A soft shadow under a mask (painted under what is there)."""
    s = blur(np.roll(np.roll(m, int(p.units(dy)), 0), int(p.units(dx)), 1), p.units(soft))
    p.paint(s, color=color, alpha=alpha, under=True)


# ---------------------------------------------------------------------------------------------------- the mirror

FRAME = 48          # the frame's band on the screen (HUD px), drawn 1:1


# ---------------------------------------------------------------------------------------------------- the wardrobe

def strip(name="strip"):
    """The panel behind a column of buttons (nine pieces, corners of 40 px): plain paper, a soft shadow."""
    p = cell(name, 120)
    m = p.mask(rounded(0.9, 0.9, 0.64, 12))
    soft(p, m)
    p.paint(m, color=PAPER)
    return p


def disc():
    """A round button (white, tinted by the game)."""
    p = cell("disc", 168)
    p.paint(p.circle_mask(0, 0, 0.9), color=WHITE)
    return p


def shadow():
    """The soft shadow under a round button."""
    p = cell("shadow", 168)
    X, Y = p.grid()
    p.paint(np.clip((0.98 - np.hypot(X, Y)) / 0.34, 0, 1) ** 1.5, color=INK_SOFT)
    return p


def ring():
    """The line round what is chosen or worn (white, tinted)."""
    p = cell("ring", 196)
    p.paint(np.clip(p.circle_mask(0, 0, 0.94) - p.circle_mask(0, 0, 0.85), 0, 1), color=WHITE)
    return p


def swatch():
    """A colour's dot (white, tinted)."""
    p = cell("swatch", 48)
    p.paint(p.circle_mask(0, 0, 0.9), color=WHITE)
    return p


def ribbon_end(name, left):
    """A label's end (rose, round); the middle (ribbon_mid) is stretched between the two."""
    w, h = 96, 112
    p = Piece(name, w, h, (w / 2, h / 2), h / 2)       # units: 56 px; x -0.86 .. 0.86
    s = -1 if left else 1
    far = 0.62
    m = np.maximum(p.circle_mask((far - 0.47) * s, -0.15, 0.47), p.mask([(-0.9 * s, -0.62), ((far - 0.47) * s, -0.62), ((far - 0.47) * s, 0.32), (-0.9 * s, 0.32)]))
    p.paint(m, color=ROSE)
    return p


def ribbon_mid():
    w, h = 64, 112
    p = Piece("ribbon_mid", w, h, (w / 2, h / 2), h / 2)
    p.paint(p.mask([(-2, -0.62), (2, -0.62), (2, 0.32), (-2, 0.32)]), color=ROSE)
    return p


def tag():
    """A label for dark words (nine pieces, corners of 22 px): paper, a soft shadow."""
    p = cell("tag", 96)
    m = p.mask(rounded(0.9, 0.84, 0.46, 10))
    soft(p, m)
    p.paint(m, color=PAPER)
    return p


def plate():
    """A dark label for light words (nine pieces)."""
    p = cell("plate", 96)
    p.paint(p.mask(rounded(0.92, 0.86, 0.48, 10)), color=INK_SOFT, alpha=0.94)
    return p


# ---------------------------------------------------------------------------------------------------- the charms

# ---------------------------------------------------------------------------------------------------- the cursor

def cursor():
    """A hand's pointer: a white ring with a soft shadow (the game fills it with the hand's colour)."""
    p = cell("cursor", 112)
    m = p.circle_mask(0, 0, 0.62)
    soft(p, m, dy=0.06, soften=0.1, alpha=0.4)
    p.paint(m, color=WHITE)
    return p


def dwell_dot():
    p = cell("dwell_dot", 40)
    p.paint(p.circle_mask(0, 0, 0.86), color=WHITE)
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


def logo(name="logo", width=1024, height=384, fill=ROSE, edge=True):
    """The game's name: round strokes in one colour, a white edge, a soft shadow. A round dot on the i, a round one under the !."""
    p = Piece(name, width, height, (width * 0.05, height * 0.8), height * 0.58)
    M = np.zeros((p.H, p.W), np.float32)
    for _, pts, dot in letters():
        M = np.maximum(M, p.line_mask(pts, 0.25))
        if dot:
            M = np.maximum(M, p.circle_mask(dot[1], dot[2] + (0.03 if dot[0] == "star" else 0), 0.15))
    M = erode(dilate(M, 6), 6)       # a thick polyline's segments leave hairline cracks at their joints: close them
    if edge:
        out = dilate(M, p.units(0.085))
        soft(p, out, dy=0.05, soften=0.04, alpha=0.30)
        p.paint(out, color=WHITE)
    p.paint(M, color=fill)
    return p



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


THEME_STYLE = {   # a theme card's colour
    "princess": "#E08BA9", "fairy": "#7DBE9C", "mermaid": "#5FB3BB", "hero": "#CC5058", "summer": "#EBAA55", "winter": "#86B2DB", "party": "#9C82C9"}


def theme_glyph(p, name, k=1.0, cx=0.0, cy=0.0):
    """A theme's sign as one flat shape."""
    T = lambda pts: [(cx + x * k, cy + y * k) for x, y in pts]
    if name == "princess":
        m = p.mask(T([(-0.72, 0.5), (-0.8, -0.38), (-0.4, 0.02), (0, -0.62), (0.4, 0.02), (0.8, -0.38), (0.72, 0.5)]))
        for x, y in ((-0.8, -0.44), (0, -0.7), (0.8, -0.44)):
            m = np.maximum(m, p.circle_mask(cx + x * k, cy + y * k, 0.1 * k))
        return m
    if name == "fairy":
        m = p.line_mask(T([(0, -0.35), (0, 0.5)]), 0.1 * k)
        for s in (-1, 1):
            m = np.maximum(m, p.mask(T(catmull([(0.08 * s, -0.05), (0.3 * s, -0.62), (0.8 * s, -0.66), (0.72 * s, -0.12), (0.3 * s, 0.06)], True, 10))))
            m = np.maximum(m, p.mask(T(catmull([(0.08 * s, 0.08), (0.5 * s, 0.08), (0.58 * s, 0.5), (0.26 * s, 0.6)], True, 10))))
        return m
    if name == "mermaid":
        body = p.mask(T(catmull([(-0.3, -0.75), (0.3, -0.75), (0.3, -0.2), (0.08, 0.34), (-0.08, 0.34), (-0.3, -0.2)], True, 10)))
        for s in (-1, 1):
            body = np.maximum(body, p.mask(T(catmull([(0, 0.22), (0.4 * s, 0.4), (0.72 * s, 0.72), (0.2 * s, 0.66)], True, 10))))
        return body
    if name == "hero":
        import ui_art
        return ui_art.star(p, cx, cy + 0.04 * k, 0.8 * k)
    if name == "summer":
        m = p.circle_mask(cx, cy, 0.4 * k)
        for i in range(10):
            a = 2 * math.pi * i / 10
            m = np.maximum(m, p.line_mask(T([(math.cos(a) * 0.56, math.sin(a) * 0.56), (math.cos(a) * 0.76, math.sin(a) * 0.76)]), 0.11 * k))
        return m
    if name == "winter":
        m = np.zeros((p.H, p.W), np.float32)
        for i in range(6):
            a = math.pi * i / 3
            d = (math.cos(a), math.sin(a))
            m = np.maximum(m, p.line_mask(T([(0, 0), (d[0] * 0.78, d[1] * 0.78)]), 0.1 * k))
            for s in (-1, 1):
                b = a + s * 0.8
                m = np.maximum(m, p.line_mask(T([(d[0] * 0.46, d[1] * 0.46), (d[0] * 0.46 + math.cos(b) * 0.25, d[1] * 0.46 + math.sin(b) * 0.25)]), 0.09 * k))
        return m
    m = p.mask(T(ellipse_pts(0, -0.2, 0.46, 0.54, 48)))                       # party: a balloon
    m = np.maximum(m, p.mask(T([(0, 0.3), (0.1, 0.44), (-0.1, 0.44)])))
    return np.maximum(m, p.line_mask(T(catmull([(0, 0.42), (0.1, 0.56), (-0.06, 0.7), (0.02, 0.84)], False, 8)), 0.05 * k))


def theme_card(name):
    """A theme's card (the show's roulette): its colour, its sign, a paper foot for its name (the game writes it)."""
    w, h = 220, 296
    p = Piece("card_" + name, w, h, (w / 2, h / 2), w / 2)
    m = p.mask(rounded(0.92, 1.26, 0.18, 10))
    soft(p, m, dy=0.05, soften=0.05, alpha=0.32)
    p.paint(m, color=hexc(THEME_STYLE[name]))
    p.paint(m * (p.grid()[1] > 0.78), color=PAPER)
    p.paint(theme_glyph(p, name, 0.62, 0.0, -0.24), color=PAPER)
    return p


def card_back():
    """The back of a theme card."""
    w, h = 220, 296
    p = Piece("card_back", w, h, (w / 2, h / 2), w / 2)
    m = p.mask(rounded(0.92, 1.26, 0.18, 10))
    soft(p, m, dy=0.05, soften=0.05, alpha=0.32)
    p.paint(m, color=ROSE)
    return p


def stopwatch():
    """The dressing time's stopwatch (the game writes the seconds and draws its hand)."""
    p = cell("stopwatch", 208, 232)
    case = np.maximum(p.circle_mask(0, 0.1, 0.84), p.mask(rounded(0.13, 0.16, 0.05, 6, cy=-0.84)))
    soft(p, case, dy=0.05, soften=0.05, alpha=0.3)
    p.paint(case, color=ROSE)
    p.paint(p.circle_mask(0, 0.1, 0.70), color=PAPER)
    for k in range(12):
        a = 2 * math.pi * k / 12
        r = 0.52 if k % 3 == 0 else 0.56
        p.paint(p.line_mask([(math.sin(a) * 0.61, 0.1 - math.cos(a) * 0.61), (math.sin(a) * r, 0.1 - math.cos(a) * r)], 0.028), color=INK_SOFT)
    return p


def curtain():
    """The stage's velvet curtain (the left one; the game mirrors it), tied back with a plain band. Drawn at half size."""
    w, h = 220, 560
    p = Piece("curtain", w, h, (0, 0), w)          # units: x 0..1, y 0..2.55
    X, Y = p.grid()
    tie_y = 1.38
    gather = np.exp(-((Y - tie_y) / 0.34) ** 2)
    edge = np.minimum(0.86 + 0.03 * np.sin(Y * 3.0) - 0.40 * gather + 0.08 * np.clip(Y - tie_y, 0, None), 0.98)
    m = blur((X < edge).astype(np.float32), 2)
    k = X / np.maximum(edge, 0.05)                 # 0 at the wall, 1 at the inner edge
    a = k * 6.5 * math.pi + 0.5 * np.sin(Y * 1.7) + 0.35 * np.sin(k * 11)
    light = (0.5 + 0.5 * np.sin(a)) ** 1.4 * 0.75 + 0.25 * (0.5 + 0.5 * np.sin(a * 2.3 + 1))
    lo, hi = np.asarray(hexc("#2C0E24"), np.float32), np.asarray(hexc("#7E2A55"), np.float32)
    col = lo * (1 - light[..., None]) + hi * light[..., None]
    p.paint(m, color=np.clip(col * (0.80 + 0.20 * np.clip(1 - np.abs(Y - 0.9) / 1.6, 0, 1))[..., None], 0, 1))
    band = p.line_mask(catmull([(-0.02, tie_y - 0.10), (0.22, tie_y + 0.01), (0.48, tie_y - 0.03)], False, 10), 0.085)
    p.paint(band * m, color=hexc("#A94463"))
    return p


def audience_row():
    """A row of the audience's silhouettes along the bottom (tiled): dark heads and shoulders,
    cat ears, buns, a bow, a cap, phones held up."""
    w, h = 1024, 220
    p = Piece("audience", w, h, (0, 0), h / 2)        # units: 110 px; x 0..9.3, y 0..2
    rng = np.random.default_rng(12)
    ink = np.asarray(hexc("#1B0D1E"), np.float32)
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
        p.paint(shape, color=ink)
        if rng.uniform() < 0.35:
            side = rng.choice([-1, 1])
            px_, py_ = hx + side * 0.55, hy - 0.55
            phones.append((px_, py_))
            arm = p.line_mask([(hx + side * 0.45, hy + 0.7), (px_, py_ + 0.18)], 0.16)
            p.paint(arm, color=ink)
        x += rng.uniform(0.85, 1.15)
        k += 1
    for px_, py_ in phones:
        ph = p.mask(rounded(0.13, 0.21, 0.04, 4, cx=px_, cy=py_))
        p.paint(dilate(ph, p.units(0.025)), color=ink)
        p.paint(ph, color=hexc("#CFEFFF"))
        p.paint(blur(p.circle_mask(px_, py_, 0.3), p.units(0.1)) * np.clip(p.grid()[1] / 0.3, 0, 1), color=WHITE, alpha=0.35)      # (gone at the picture's top edge)
    return p


class Audience:
    """Two rows of it in one picture (the further one darker, 40 higher, a little to the left): on the box every layer is paid for."""
    name = "audience"

    def image(self):
        front, rest = audience_row().image()[0].astype(np.float32) / 255, None
        up, left = 41, 102                      # 40 and 100 of the screen's pixels (the picture is 1024 wide for 1000)
        out = np.zeros((front.shape[0] + up, front.shape[1], 4), np.float32)
        back = np.roll(front, -left, axis=1)
        back[..., :3] *= (0.62, 0.55, 0.72)
        out[:front.shape[0]] = back
        out[front.shape[0]:] = out[front.shape[0] - 1]
        a = front[..., 3:]
        under = out[up:].copy()
        alpha = a + under[..., 3:] * (1 - a)
        out[up:, :, :3] = (front[..., :3] * a + under[..., :3] * under[..., 3:] * (1 - a)) / np.maximum(alpha, 1e-4)
        out[up:, :, 3:] = alpha
        return (np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), None


def stage_open(curtain_picture):
    """The stage with its curtains drawn aside and its darker edges, one picture (stage_open.png): what stands still in the show is painted
    into the room, not drawn over it every frame. The same places and sums as DressGameHud.DrawStage and Tundu/DressBackdrop."""
    room = np.asarray(Image.open(os.path.join(ART, "stage.png")).convert("RGB"), np.float32) / 255
    h, w = room.shape[:2]
    linear = np.where(room <= 0.04045, room / 12.92, ((room + 0.055) / 1.055) ** 2.4)
    # the darker edges, worked out at the corners of the game's 24 x 14 grid and even in between, on its two triangles
    gx, gy = np.meshgrid(np.linspace(-1, 1, 25), np.linspace(-1, 1, 15))
    r = np.sqrt(np.sqrt(gx ** 4 + gy ** 4))
    t = np.clip((r - 0.62) / (1.18 - 0.62), 0, 1)
    k = t * t * (3 - 2 * t) * 0.62
    fx, fy = np.meshgrid((np.arange(w) + 0.5) / w * 24, (h - np.arange(h) - 0.5) / h * 14)       # (from the bottom)
    ix, iy = np.minimum(fx.astype(int), 23), np.minimum(fy.astype(int), 13)
    u, v = fx - ix, fy - iy
    a00, a10, a01, a11 = k[iy, ix], k[iy, ix + 1], k[iy + 1, ix], k[iy + 1, ix + 1]
    edge = np.where(u + v <= 1, a00 + (a10 - a00) * u + (a01 - a00) * v, a11 + (a01 - a11) * (1 - u) + (a10 - a11) * (1 - v))[..., None]
    dark = np.asarray((0.08, 0.03, 0.12))
    dark = np.where(dark <= 0.04045, dark / 12.92, ((dark + 0.055) / 1.055) ** 2.4)
    linear = linear * (1 - edge) + dark * edge
    out = np.where(linear <= 0.0031308, linear * 12.92, 1.055 * np.maximum(linear, 1e-6) ** (1 / 2.4) - 0.055)
    left = np.asarray(Image.fromarray(curtain_picture, "RGBA").convert("RGBa").resize((280, 1150), Image.BICUBIC).convert("RGBA"), np.float32) / 255
    left = left[30:30 + h, 10:]
    for flip in (False, True):
        c = left[:, ::-1] if flip else left
        part = out[:, w - c.shape[1]:] if flip else out[:, :c.shape[1]]
        part[:] = c[..., :3] * c[..., 3:] + part * (1 - c[..., 3:])
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(ART, "stage_open.png"), optimize=True)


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
    """What a big word stands on (Bukur!)."""
    w, h = 520, 300
    p = Piece("burst", w, h, (w / 2, h / 2), h / 2)
    m = p.mask(rounded(1.5, 0.62, 0.62, 16))
    soft(p, m, dy=0.05, soften=0.06, alpha=0.35)
    p.paint(m, color=ROSE)
    return p


def pose_card():
    """The card a runway pose is shown on."""
    w, h = 260, 330
    p = Piece("pose_card", w, h, (w / 2, h / 2), w / 2)
    m = p.mask(rounded(0.93, 1.2, 0.18, 10))
    soft(p, m, dy=0.05, soften=0.06, alpha=0.4)
    p.paint(m, color=ROSE)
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
    p.paint(m, color=PAPER)
    return p


def desk():
    """The judges' desk from the front: painted wood, three name plates (the game writes the names)."""
    w, h = 1280, 200
    p = Piece("desk", w, h, (w / 2, 0), h / 2)       # units: 100 px; x -6.4..6.4, y 0..2
    front = p.mask([(-6.1, 0.3), (6.1, 0.3), (6.0, 2.0), (-6.0, 2.0)])
    X, Y = p.grid()
    p.paint(front, color=np.asarray(hexc("#EADDD2"), np.float32) * (1 - 0.10 * np.clip((Y - 0.3) / 1.7, 0, 1))[..., None])
    p.paint(front * np.clip(1 - (Y - 0.3) / 0.22, 0, 1), color=INK_SOFT, alpha=0.30)        # the top's shadow on it
    p.paint(p.mask(rounded(6.3, 0.16, 0.10, 8, cy=0.2)), color=PAPER)
    for cx in (-3.6, 0.0, 3.6):
        p.paint(p.mask(rounded(1.12, 0.30, 0.16, 8, cx=cx, cy=0.94)), color=INK_SOFT)
    return p


def paddle():
    """A judge's score paddle: a paper disc on a wooden stick (the game writes the stars on it)."""
    p = cell("paddle", 176, 280)
    p.paint(p.line_mask([(0, 0.5), (0, 1.48)], 0.13), color=hexc("#C99C74"))
    m = p.circle_mask(0, -0.2, 0.88)
    soft(p, m, dy=0.04, soften=0.05, alpha=0.3)
    p.paint(m, color=PAPER)
    p.paint(np.clip(p.circle_mask(0, -0.2, 0.80) - p.circle_mask(0, -0.2, 0.765), 0, 1), color=ROSE)
    return p


def speech():
    """A speech bubble (nine pieces; the tail below its middle is a piece of its own)."""
    p = cell("speech", 96)
    m = p.mask(rounded(0.9, 0.84, 0.46, 10))
    soft(p, m)
    p.paint(m, color=PAPER)
    return p


def speech_tail():
    p = cell("speech_tail", 64)
    p.paint(p.mask([(-0.5, -1.0), (0.5, -1.0), (-0.1, 0.9)]), color=PAPER)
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
    return logo("logo_white", width=768, height=288, fill=WHITE, edge=False)


def gift_box():
    p = cell("gift_box", 240)
    box = p.mask(rounded(0.78, 0.56, 0.06, 6, cy=0.36))
    soft(p, box, dy=0.05, soften=0.05, alpha=0.3)
    p.paint(box, color=ROSE)
    p.paint(box * np.clip(1 - (p.grid()[1] + 0.2) / 0.2, 0, 1), color=ROSE_DEEP, alpha=0.5)
    p.paint(p.mask([(-0.12, -0.2), (0.12, -0.2), (0.12, 0.92), (-0.12, 0.92)]) * box, color=PAPER)
    return p


def gift_lid():
    p = cell("gift_lid", 240)
    lid = p.mask(rounded(0.88, 0.2, 0.06, 6, cy=0.24))
    p.paint(lid, color=hexc("#DE7390"))
    p.paint(p.mask([(-0.13, 0.0), (0.13, 0.0), (0.13, 0.46), (-0.13, 0.46)]) * lid, color=PAPER)
    for s in (-1, 1):
        loop = p.mask(catmull([(0.0, 0.04), (0.36 * s, -0.42), (0.7 * s, -0.24), (0.42 * s, 0.04)], True, 10))
        p.paint(loop, color=PAPER)
        p.paint(p.mask(catmull([(0.12 * s, -0.02), (0.36 * s, -0.27), (0.54 * s, -0.18), (0.36 * s, -0.01)], True, 10)), color=hexc("#DCCBC0"))
    p.paint(p.circle_mask(0, 0.02, 0.13), color=hexc("#EBDDD2"))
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
    p.paint(m, color=np.clip(col, 0, 1))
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
    """The photo album (the photos taken fly into it)."""
    p = cell("album", 128)
    book = p.mask(rounded(0.7, 0.86, 0.08, 6))
    soft(p, book, dy=0.06, soften=0.06, alpha=0.3)
    p.paint(book, color=ROSE)
    p.paint(book * (p.grid()[0] < -0.5), color=ROSE_DEEP)
    p.paint(p.mask(rounded(0.36, 0.3, 0.05, 6, cx=0.1, cy=-0.2)), color=PAPER)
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
    return [theme_card(n) for n in THEME_STYLE] + [card_back(), stopwatch(), curtain(), Audience(), flash(),
                                                   burst(), pose_card()] + \
           [pose_figure(n) for n in POSE_FIGURES] + [desk(), paddle(), speech(), speech_tail(), cover_paper(), logo_white(),
                                                     gift_box(), gift_lid()] + \
           [fabric_swatch(n) for n in ("rainbow", "glitter", "gold", "galaxy")] + [album(), polaroid()]


# ---------------------------------------------------------------------------------------------------- the sheet

def hud_cells():
    return [strip(), disc(), shadow(), ring(), swatch(), ribbon_end("ribbon_l", True), ribbon_end("ribbon_r", False), ribbon_mid(), tag(), plate(),
            cursor(), dwell_dot(), logo(), white()]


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


def star_cell(name, color, alpha=1.0):
    p = cell(name, 128)
    import ui_art
    p.paint(ui_art.star(p, 0, 0.06, 0.92), color=color, alpha=alpha)
    return p


def old_cells():
    """The white icons of ui_art.py (categories, actions), the stars, the themes' signs."""
    import ui_art
    cells = []
    for name, f in ui_art.ICONS.items():
        c = ui_art.cell(name, 128)
        f(c)
        cells.append(c)
    for name, colour in THEME_STYLE.items():
        c = cell("theme_" + name, 160)
        c.paint(theme_glyph(c, name), color=hexc(colour))
        cells.append(c)
    return cells + [star_cell("star_full", SUN), star_cell("star_empty", INK_SOFT, 0.35), ui_art.glow_cell()]


def font(size, bold=True):
    try:
        return ImageFont.truetype("arialbd.ttf" if bold else "arial.ttf", size)
    except OSError:
        return ImageFont.load_default()


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--only", nargs="*", help="draw only these cells into out/only.png (nothing written to the game)")
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    if args.only:
        names = set(args.only)
        imgs = [c.image()[0] for c in hud_cells() + old_cells() + show_cells() + fx_cells() if c.name in names]
        sheet = np.zeros((max(i.shape[0] for i in imgs), sum(i.shape[1] + 8 for i in imgs), 4), np.uint8)
        x = 0
        for i in imgs:
            sheet[:i.shape[0], x:x + i.shape[1]] = i
            x += i.shape[1] + 8
        save_preview(sheet, os.path.join(OUT, "only.png"))
        return
    sheets = {}
    for sheet_name, cells in (("dress_ui", hud_cells() + old_cells()), ("dress_show", show_cells())):
        images = {c.name: c.image()[0] for c in cells}
        rects, height = pack(images)
        sheet = np.zeros((height, 2048, 4), np.uint8)
        for name, (x, y, w, h) in rects.items():
            sheet[y:y + h, x:x + w] = images[name]
        Image.fromarray(sheet, "RGBA").save(os.path.join(ART, sheet_name + ".png"), optimize=True)
        sheets[sheet_name] = (rects, height)
        print(f"{sheet_name}: {len(rects)} pictures, 2048 x {height}")
        if args.preview:
            save_preview(sheet, os.path.join(OUT, sheet_name + ".png"))
    stage_open(images["curtain"])
    (rects, height), (show_rects, show_height) = sheets["dress_ui"], sheets["dress_show"]
    with open(os.path.join(ART, "dress_ui.json"), "w", encoding="utf-8") as f:
        json.dump({"size": [2048, height], "rects": [{"name": n, "rect": list(r)} for n, r in rects.items()],
                   "showSize": [2048, show_height], "show": [{"name": n, "rect": list(r)} for n, r in show_rects.items()]}, f, indent=1)
    fx_sheet = np.zeros((256, 512, 4), np.uint8)
    for k, c in enumerate(fx_cells()):
        fx_sheet[(k // 4) * 128:(k // 4 + 1) * 128, (k % 4) * 128:(k % 4 + 1) * 128] = c.image()[0]
    Image.fromarray(fx_sheet, "RGBA").save(os.path.join(ART, "dress_fx.png"))
    if args.preview:
        save_preview(fx_sheet, os.path.join(OUT, "dress_fx.png"))


def save_preview(rgba, path, bg=(70, 56, 96)):
    a = rgba[..., 3:4].astype(np.float32) / 255
    comp = rgba[..., :3] * a + np.array(bg, np.float32) * (1 - a)
    Image.fromarray(comp.astype(np.uint8)).save(path)


if __name__ == "__main__":
    main()
