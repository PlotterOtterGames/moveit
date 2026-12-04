"""Shpata!'s display lettering (2026-11-25, the console polish): our own chunky rounded capitals, drawn as strokes like the
logo's and Superboks!'s comic words (no font file: Fredoka/Nunito need a download), for every big word on the screen:
the calls ("RAUNDI 1", "NË UJË!"), the titles, the names on the plates, the clock.

    motion-service-py/.venv/Scripts/python tools/sword/lettering.py --preview      (a page of words: out/lettering.png)

The whole Albanian alphabet (A-Z, Ë, Ç), the digits and the punctuation the game's words use, each glyph a picture of its
own in the sheet (tools/sword/art.py packs them), drawn as a sticker: a soft shadow, a dark outline round the letter and
its 3D edge (stepped down and a little right), the face with a light gradient and a gloss along the top of each stroke.
Two sets:

    white   the face white to a light grey, the edge grey: the HUD tints it (any colour: the call's, a fighter's)
    gold    the face cream to gold to amber, a bronze edge: the titles and the big wins, drawn as they are

Metrics in em (x right, y down: 0 the capitals' top, 1 the baseline): each glyph's advance; its picture's em origin in
pixels (where (0, 0) of the em box lies in it) at PPE pixels per em. The game lays words out from them (SwordLettering.cs).
Digits share one advance (a clock that doesn't jiggle).
"""
import argparse
import math
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "dress"))
from draw import Piece, blur, catmull, dilate, erode, hexc  # noqa: E402

PPE = 112                 # pixels per em in the sheet (the calls show at 60-130 px: drawn a little up or down)
W = 0.22                  # the stroke's width (em)
T, B = W / 2, 1 - W / 2   # the top and bottom strokes' middles (their outer edges at 0 and 1)
DOT = 0.13                # a dot's radius (i, !, Ë's diaeresis)
DIGIT = 0.74              # every digit's advance
OUTLINE = 0.065           # the outline round the letter and its edge (em)
EDGE = (0.085, 0.03)      # the 3D edge: down and right (em)
INK = hexc("#1E1530")     # the outline: a deep violet-black


def arc(cx, cy, rx, a0, a1, n=28, ry=None):
    """Points on an ellipse from angle a0 to a1 (degrees, 0 = right, 90 = down: y down)."""
    ry = rx if ry is None else ry
    return [(cx + math.cos(math.radians(a)) * rx, cy + math.sin(math.radians(a)) * ry) for a in np.linspace(a0, a1, n)]


def _o(cx, rx, ry=0.395, cy=0.5):
    return arc(cx, cy, rx, 0, 360, 56, ry)


def _p_bowl(top=T, mid=0.52, x=0.42):
    r = (mid - top) / 2
    return [(0.11, top), (x, top)] + arc(x, top + r, r * 1.08, -90, 90, 20, r) + [(x, mid), (0.11, mid)]


# char -> (strokes (polylines), dots (x, y), advance, thin strokes (polylines drawn at 0.7 of the width))
GLYPHS = {
    "A": ([[(0.1, B), (0.41, T), (0.72, B)], [(0.23, 0.65), (0.59, 0.65)]], [], 0.82, []),
    "B": ([[(0.11, T), (0.11, B)],
           [(0.11, T), (0.42, T)] + arc(0.42, 0.295, 0.2, -90, 90, 20, 0.185) + [(0.42, 0.48), (0.11, 0.48)],
           [(0.11, 0.48), (0.45, 0.48)] + arc(0.45, 0.685, 0.215, -90, 90, 20, 0.205) + [(0.45, B), (0.11, B)]], [], 0.79, []),
    "C": ([arc(0.47, 0.5, 0.36, -42, -318, 40, 0.39)], [], 0.83, []),
    "D": ([[(0.11, T), (0.11, B)], [(0.11, T), (0.36, T)] + arc(0.36, 0.5, 0.38, -90, 90, 30, 0.39) + [(0.36, B), (0.11, B)]], [], 0.86, []),
    "E": ([[(0.66, T), (0.11, T), (0.11, B), (0.68, B)], [(0.11, 0.5), (0.57, 0.5)]], [], 0.79, []),
    "F": ([[(0.66, T), (0.11, T), (0.11, B)], [(0.11, 0.5), (0.56, 0.5)]], [], 0.75, []),
    "G": ([arc(0.46, 0.5, 0.35, -40, -360, 44, 0.39) + [(0.55, 0.5)]], [], 0.92, []),
    "H": ([[(0.11, T), (0.11, B)], [(0.71, T), (0.71, B)], [(0.11, 0.5), (0.71, 0.5)]], [], 0.82, []),
    "I": ([[(0.11, T), (0.11, B)]], [], 0.22, []),
    "J": ([[(0.52, T), (0.52, 0.62)] + arc(0.3, 0.62, 0.22, 0, 180, 20, 0.27)], [], 0.63, []),
    "K": ([[(0.11, T), (0.11, B)], [(0.68, T), (0.13, 0.6)], [(0.33, 0.43), (0.71, B)]], [], 0.8, []),
    "L": ([[(0.11, T), (0.11, B), (0.62, B)]], [], 0.72, []),
    "M": ([[(0.11, B), (0.11, T), (0.47, 0.62), (0.83, T), (0.83, B)]], [], 0.94, []),
    "N": ([[(0.11, B), (0.11, T), (0.72, B), (0.72, T)]], [], 0.83, []),
    "O": ([_o(0.48, 0.37)], [], 0.96, []),
    "P": ([[(0.11, B), (0.11, T)], _p_bowl()], [], 0.76, []),
    "Q": ([_o(0.48, 0.37), [(0.57, 0.66), (0.86, 0.97)]], [], 0.96, []),
    "R": ([[(0.11, B), (0.11, T)], _p_bowl(), [(0.4, 0.52), (0.72, B)]], [], 0.81, []),
    "S": ([arc(0.4, 0.3, 0.26, 338, 90, 26, 0.19) + arc(0.4, 0.695, 0.28, 270, 525, 30, 0.195)], [], 0.79, []),
    "T": ([[(0.11, T), (0.71, T)], [(0.41, T), (0.41, B)]], [], 0.82, []),
    "U": ([[(0.11, T), (0.11, 0.58)] + arc(0.41, 0.58, 0.3, 180, 0, 26, 0.31) + [(0.71, 0.58), (0.71, T)]], [], 0.82, []),
    "V": ([[(0.11, T), (0.42, B), (0.73, T)]], [], 0.84, []),
    "W": ([[(0.11, T), (0.3, B), (0.53, 0.38), (0.76, B), (0.95, T)]], [], 1.06, []),
    "X": ([[(0.11, T), (0.71, B)], [(0.71, T), (0.11, B)]], [], 0.82, []),
    "Y": ([[(0.11, T), (0.41, 0.52), (0.71, T)], [(0.41, 0.52), (0.41, B)]], [], 0.82, []),
    "Z": ([[(0.11, T), (0.69, T), (0.11, B), (0.71, B)]], [], 0.82, []),
    "0": ([_o(0.37, 0.26, 0.39)], [], DIGIT, []),
    "1": ([[(0.2, 0.28), (0.47, T), (0.47, B)]], [], DIGIT, []),
    "2": ([arc(0.37, 0.33, 0.25, 196, 392, 26, 0.22) + [(0.11, B), (0.64, B)]], [], DIGIT, []),
    "3": ([arc(0.36, 0.3, 0.24, 202, 450, 26, 0.19), [(0.25, 0.495), (0.37, 0.495)] + arc(0.36, 0.695, 0.27, 270, 520, 26, 0.195)], [], DIGIT, []),
    "4": ([[(0.52, B), (0.52, T), (0.1, 0.66), (0.66, 0.66)]], [], DIGIT, []),
    "5": ([[(0.61, T), (0.2, T), (0.15, 0.47)] + arc(0.37, 0.665, 0.26, 222, 515, 28, 0.225)], [], DIGIT, []),
    "6": ([catmull([(0.6, 0.12), (0.38, 0.14), (0.18, 0.3), (0.12, 0.52), (0.12, 0.66)], False, 8) + arc(0.37, 0.655, 0.25, 180, 540, 40, 0.235)], [], DIGIT, []),
    "7": ([[(0.11, T), (0.63, T), (0.28, B)]], [], DIGIT, []),
    "8": ([arc(0.37, 0.3, 0.21, 0, 360, 36, 0.19), arc(0.37, 0.69, 0.255, 0, 360, 40, 0.2)], [], DIGIT, []),
    "9": ([arc(0.37, 0.345, 0.25, 0, 360, 40, 0.235), catmull([(0.62, 0.34), (0.61, 0.58), (0.48, 0.8), (0.3, 0.88), (0.13, 0.88)], False, 8)], [], DIGIT, []),
    "!": ([[(0.11, T), (0.11, 0.58)]], [(0.11, 0.87)], 0.22, []),
    "?": ([catmull([(0.12, 0.3), (0.2, 0.14), (0.36, 0.1), (0.53, 0.15), (0.6, 0.3), (0.53, 0.43), (0.38, 0.51), (0.36, 0.6)], False, 8)], [(0.36, 0.87)], 0.72, []),
    ".": ([], [(0.11, 0.87)], 0.22, []),
    ",": ([[(0.13, 0.84), (0.07, 1.03)]], [], 0.22, []),
    ":": ([], [(0.11, 0.41), (0.11, 0.87)], 0.22, []),
    "-": ([[(0.11, 0.56), (0.45, 0.56)]], [], 0.56, []),
    "+": ([[(0.11, 0.53), (0.6, 0.53)], [(0.355, 0.29), (0.355, 0.77)]], [], 0.71, []),
    "·": ([], [(0.11, 0.52)], 0.22, []),
    "/": ([[(0.52, T - 0.02), (0.11, B + 0.02)]], [], 0.63, []),
    "'": ([[(0.11, T - 0.02), (0.09, 0.32)]], [], 0.22, []),
    "*": ([], [], 0.86, []),   # a star (drawn below): the stars in "3 *" lines
}

# the two with marks: Ë's two dots above, Ç's cedilla below
GLYPHS["Ë"] = (GLYPHS["E"][0], [(0.25, -0.2), (0.57, -0.2)], GLYPHS["E"][2], [])
GLYPHS["Ç"] = (GLYPHS["C"][0], [], GLYPHS["C"][2],
                    [catmull([(0.47, 0.92), (0.47, 1.02), (0.6, 1.08), (0.55, 1.2), (0.36, 1.21)], False, 8)])
SPACE = 0.45
TRACK = 0.07              # the space between two letters (em)


def star_points(cx, cy, r, inner=0.48):
    pts = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        rr = r if k % 2 == 0 else r * inner
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    return pts


def glyph_mask(p, ch):
    """The glyph's strokes and dots as one mask in piece p (units: em)."""
    strokes, dots, _, thin = GLYPHS[ch]
    m = np.zeros((p.H, p.W), np.float32)
    for s in strokes:
        m = np.maximum(m, p.line_mask(s, W))
    for s in thin:
        m = np.maximum(m, p.line_mask(s, W * 0.68))
    for x, y in dots:
        m = np.maximum(m, p.circle_mask(x, y, DOT))
    if ch == "*":
        m = np.maximum(m, p.mask(star_points(0.43, 0.5, 0.47)))
    # a thick polyline leaves hairline cracks where its segments meet: close them
    return erode(dilate(m, 5), 5)


def _shift(m, down, right):
    out = np.zeros_like(m)
    h, w = m.shape
    if down >= h or right >= w:
        return out
    out[down:, right:] = m[:h - down, :w - right]
    return out


def glyph_piece(ch, style):
    """Glyph `ch` as a sticker in `style` ("white" or "gold"): a Piece and its em origin (px in the picture)."""
    _, dots, adv, thin = GLYPHS[ch]
    top = -0.42 if any(y < 0 for _, y in dots) else -0.2
    bottom = 1.42 if thin else 1.26
    left, right = -0.2, adv + 0.24
    w = int(math.ceil((right - left) * PPE))
    h = int(math.ceil((bottom - top) * PPE))
    origin = (-left * PPE, -top * PPE)
    name = f"{style}_{ord(ch):04x}"
    p = Piece(name, w, h, origin, PPE)
    L = glyph_mask(p, ch)
    # the 3D edge: the letter stepped down (and a little right) a pixel at a time
    dd, dr = int(p.units(EDGE[0])), int(p.units(EDGE[1]))
    E = np.zeros_like(L)
    steps = max(1, dd)
    for k in range(1, steps + 1, max(1, steps // 12)):
        E = np.maximum(E, _shift(L, k, int(round(dr * k / steps))))
    E = np.maximum(E, _shift(L, dd, dr))
    allm = np.maximum(L, E)
    O = dilate(allm, p.units(OUTLINE))
    # a soft shadow under it all (reads on any background)
    S = blur(_shift(O, int(p.units(0.05)), int(p.units(0.02))), p.units(0.035))
    p.paint(S, color=(0.05, 0.02, 0.08), alpha=0.45)
    p.paint(O, color=INK)
    X, Y = p.grid()
    t = np.clip(Y, 0, 1)[..., None]
    if style == "gold":
        edge = np.broadcast_to(np.asarray(hexc("#8A4A12"), np.float32), (p.H, p.W, 3))
        c0, c1, c2 = (np.asarray(hexc(c), np.float32) for c in ("#FFF6CC", "#FFD23F", "#F08A1C"))
        face = np.where(t < 0.45, c0 * (1 - t / 0.45) + c1 * (t / 0.45), c1 * (1 - (t - 0.45) / 0.55) + c2 * ((t - 0.45) / 0.55))
        gloss = (1.0, 1.0, 0.94)
    else:
        edge = np.broadcast_to(np.full(3, 0.46, np.float32), (p.H, p.W, 3))
        face = np.full(3, 1.0, np.float32) * (1 - t) + np.full(3, 0.8, np.float32) * t
        gloss = (1.0, 1.0, 1.0)
    # the edge a little lighter at its top (a bevel catching the light)
    edge_shade = np.clip(1.0 - 0.25 * (_shift(L, max(1, dd // 3), 0) * (1 - L)), 0.75, 1.0)[..., None]
    p.paint(E * (1 - L), color=np.clip(edge * edge_shade, 0, 1))
    # the face, round and lit from the top left (a soft inner shade toward the bottom right)
    b = blur(L, p.units(0.05))
    inner = np.clip((b - 0.5) * 2.2, 0, 1)[..., None]
    light = 0.9 + 0.1 * inner
    p.paint(L, color=np.clip(face * light, 0, 1))
    # the gloss: a light band along the top of every stroke
    band = np.clip(L - _shift(dilate(L, p.units(0.008)), int(p.units(0.07)), 0), 0, 1) * erode(L, p.units(0.035))
    p.paint(blur(band, p.units(0.012)), color=gloss, alpha=0.8 if style == "gold" else 0.55)
    return p, origin, adv


def cells():
    """Every glyph in both sets: (pieces, metrics); metrics = [{ch, set, name, adv, ox, oy}]."""
    pieces, metrics = [], []
    for style in ("white", "gold"):
        for ch in GLYPHS:
            p, (ox, oy), adv = glyph_piece(ch, style)
            pieces.append(p)
            metrics.append({"ch": ch, "set": style, "name": p.name, "adv": round(adv, 4), "ox": round(ox, 2), "oy": round(oy, 2)})
    return pieces, metrics


def word_image(text, style, height_px, glyph_images, metrics, bounce=0.0):
    """A word laid out as the game does (for the preview)."""
    m = {(g["ch"], g["set"]): g for g in metrics}
    s = height_px / PPE
    x = 0.0
    parts = []
    for i, ch in enumerate(text.upper()):
        if ch == " ":
            x += SPACE * PPE * s
            continue
        g = m.get((ch, style))
        if g is None:
            continue
        img = glyph_images[g["name"]]
        dy = (bounce * (1 if i % 2 else -1)) * PPE * s
        parts.append((img, x - g["ox"] * s, -g["oy"] * s + dy, s))
        x += (g["adv"] + TRACK) * PPE * s
    if not parts:
        return None
    x0 = min(px for _, px, _, _ in parts)
    y0 = min(py for _, _, py, _ in parts)
    x1 = max(px + img.width * sc for img, px, _, sc in parts)
    y1 = max(py + img.height * sc for img, _, py, sc in parts)
    out = Image.new("RGBA", (int(x1 - x0) + 2, int(y1 - y0) + 2), (0, 0, 0, 0))
    for img, px, py, sc in parts:
        im = img.resize((max(1, int(img.width * sc)), max(1, int(img.height * sc))), Image.LANCZOS)
        out.alpha_composite(im, (int(px - x0), int(py - y0)))
    return out


def preview(path):
    pieces, metrics = cells()
    images = {p.name: Image.fromarray(p.image()[0], "RGBA") for p in pieces}
    lines = [
        ("RAUNDI 1", "white", (1.0, 1.0, 1.0), 120), ("DUELO!", "gold", None, 150), ("NË UJË!", "white", (0.55, 0.85, 1.0), 120),
        ("FITORE!", "gold", None, 150), ("HUMBE!", "white", (1.0, 0.45, 0.4), 120), ("SUPER!", "gold", None, 120),
        ("MJEKËRKUQI", "white", (1.0, 1.0, 1.0), 70), ("KALORËSI I DRAGOIT", "white", (1.0, 1.0, 1.0), 70),
        ("0:45  1/12  3X  +10", "white", (1.0, 1.0, 1.0), 70), ("SHMANGIE! BLLOKUAR! KUNDËRSULM!", "white", (0.6, 1.0, 0.6), 64),
        ("ABCÇDEFGHIJKLMNOPQRSTUVWXYZ", "white", (1.0, 1.0, 1.0), 64), ("0123456789 ? . , : - + / ' *", "gold", None, 64),
        ("SHPATA!", "gold", None, 150), ("VDEKJE E PAPRITUR!", "white", (1.0, 0.55, 0.3), 90),
    ]
    rendered = []
    for text, style, tint, h in lines:
        im = word_image(text, style, h, images, metrics, bounce=0.025)
        if tint is not None:
            a = np.asarray(im).astype(np.float32)
            a[..., :3] *= np.asarray(tint, np.float32)
            im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
        rendered.append(im)
    width = max(im.width for im in rendered) + 80
    height = sum(im.height + 24 for im in rendered) + 60
    page = Image.new("RGBA", (width, height), (70, 110, 160, 255))
    # a sky-to-sea gradient behind (the words must read on bright and dark)
    g = np.linspace(0, 1, height)[:, None]
    bg = (np.array([140, 200, 255]) * (1 - g) + np.array([30, 40, 90]) * g).astype(np.uint8)
    page = Image.fromarray(np.dstack([np.broadcast_to(bg[:, None, :], (height, width, 3)), np.full((height, width), 255, np.uint8)]).astype(np.uint8), "RGBA")
    y = 30
    for im in rendered:
        page.alpha_composite(im, (40, y))
        y += im.height + 24
    page.convert("RGB").save(path)
    print(f"  preview -> {path}")


def main():
    ap = argparse.ArgumentParser(description="Shpata!'s lettering")
    ap.add_argument("--preview", action="store_true")
    args = ap.parse_args()
    out = os.path.join(HERE, "out")
    os.makedirs(out, exist_ok=True)
    if args.preview:
        preview(os.path.join(out, "lettering.png"))


if __name__ == "__main__":
    main()
