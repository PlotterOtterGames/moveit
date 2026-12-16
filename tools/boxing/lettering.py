"""Superboks!'s display lettering (2026-12-07, the general polish): our own comic-book capitals for every big word on the
screen (the title, the names on the plates, the clock, the calls "RRËZIM!", "NOKAUT!", the count, the results), in the
style of the game's comic bursts (POW!, BAM!): Shpata!'s stroke alphabet (tools/sword/lettering.py: the whole Albanian
alphabet, the digits, the punctuation) leant forward like a comic's action lettering, heavier, with a thick ink outline,
a deep 3D block below and to the right, and halftone dots on the block. No font file.

    motion-service-py/.venv/Scripts/python tools/boxing/lettering.py --preview      (a page of words: out/lettering.png)

Two sets, each glyph a picture of its own (tools/boxing/art.py packs them into boxing_ui.png):

    white   the face white to a cool grey, the block grey: the HUD tints it (a fighter's colour, a call's)
    gold    the face lemon to sun to orange, the block a deep red: the title, the wins, the knockouts, drawn as they are

Metrics as Shpata!'s (BoxingLettering.cs reads them): in em (x right, y down: 0 the capitals' top, 1 the baseline), each
glyph's advance and its picture's em origin in pixels at PPE pixels per em; digits share one advance.
"""
import argparse
import importlib.util
import math
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "dress"))
from draw import Piece, blur, dilate, erode, hexc  # noqa: E402

_spec = importlib.util.spec_from_file_location("sword_lettering", os.path.join(REPO, "tools", "sword", "lettering.py"))
base = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(base)

PPE = base.PPE            # pixels per em (112)
W = 0.255                 # the stroke (heavier than Shpata!'s 0.22)
DOT = 0.15
LEAN = 0.17               # the forward lean: the capitals' top moved right this far (em)
OUTLINE = 0.075           # the ink round the letter and its block
BLOCK = (0.13, 0.065)     # the 3D block: down and right (em)
INK = hexc("#140C24")
TRACK = 0.06
SPACE = 0.42


def lean(pts):
    return [(x + LEAN * (1.0 - y), y) for x, y in pts]


# Shpata!'s strokes, leant forward (the dots too); the advance a little wider for the lean
GLYPHS = {}
for _ch, (_strokes, _dots, _adv, _thin) in base.GLYPHS.items():
    GLYPHS[_ch] = ([lean(s) for s in _strokes], lean(_dots), _adv + 0.02, [lean(s) for s in _thin])


def glyph_mask(p, ch):
    strokes, dots, _, thin = GLYPHS[ch]
    m = np.zeros((p.H, p.W), np.float32)
    for s in strokes:
        m = np.maximum(m, p.line_mask(s, W))
    for s in thin:
        m = np.maximum(m, p.line_mask(s, W * 0.68))
    for x, y in dots:
        m = np.maximum(m, p.circle_mask(x, y, DOT))
    if ch == "*":
        m = np.maximum(m, p.mask(lean(base.star_points(0.43, 0.5, 0.47))))
    return erode(dilate(m, 5), 5)


def halftone(p, spacing_em=0.075, angle=0.5):
    """A field of round dots (0..1 coverage per pixel), a comic's shading screen."""
    X, Y = p.grid()
    c, s = math.cos(angle), math.sin(angle)
    u = (X * c - Y * s) / spacing_em
    v = (X * s + Y * c) / spacing_em
    d = np.sqrt((u - np.round(u)) ** 2 + (v - np.round(v)) ** 2)
    return np.clip((0.33 - d) * 12.0, 0, 1).astype(np.float32)


def glyph_piece(ch, style):
    """Glyph `ch` in `style` ("white" or "gold"): a Piece, its em origin (px in the picture), its advance."""
    _, dots, adv, thin = GLYPHS[ch]
    top = -0.44 if any(y < 0 for _, y in dots) else -0.22
    bottom = 1.46 if thin else 1.32
    left, right = -0.22, adv + LEAN + 0.26
    w = int(math.ceil((right - left) * PPE))
    h = int(math.ceil((bottom - top) * PPE))
    origin = (-left * PPE, -top * PPE)
    p = Piece(f"bx_{style}_{ord(ch):04x}", w, h, origin, PPE)
    L = glyph_mask(p, ch)
    dd, dr = int(p.units(BLOCK[0])), int(p.units(BLOCK[1]))
    E = np.zeros_like(L)
    for k in range(1, dd + 1):
        E = np.maximum(E, base._shift(L, k, int(round(dr * k / max(1, dd)))))
    allm = np.maximum(L, E)
    O = dilate(allm, p.units(OUTLINE))
    S = blur(base._shift(O, int(p.units(0.06)), int(p.units(0.03))), p.units(0.04))
    p.paint(S, color=(0.03, 0.01, 0.06), alpha=0.5)
    p.paint(O, color=INK)
    X, Y = p.grid()
    t = np.clip(Y, 0, 1)[..., None]
    if style == "gold":
        block = np.asarray(hexc("#B8321E"), np.float32)
        c0, c1, c2 = (np.asarray(hexc(c), np.float32) for c in ("#FFFBB0", "#FFD93A", "#FF8C1A"))
        face = np.where(t < 0.5, c0 * (1 - t / 0.5) + c1 * (t / 0.5), c1 * (1 - (t - 0.5) / 0.5) + c2 * ((t - 0.5) / 0.5))
    else:
        block = np.full(3, 0.5, np.float32)
        face = np.full(3, 1.0, np.float32) * (1 - t) + np.asarray((0.84, 0.86, 0.92), np.float32) * t
    only_block = E * (1 - L)
    p.paint(only_block, color=block)
    # the block's halftone: darker dots, more of them toward its far side
    p.paint(only_block * halftone(p) * 0.55, color=block * 0.55)
    # the face lit from the top left, a light band along the top of each stroke
    b = blur(L, p.units(0.05))
    inner = np.clip((b - 0.5) * 2.2, 0, 1)[..., None]
    p.paint(L, color=np.clip(face * (0.9 + 0.1 * inner), 0, 1))
    band = np.clip(L - base._shift(dilate(L, p.units(0.008)), int(p.units(0.075)), 0), 0, 1) * erode(L, p.units(0.035))
    p.paint(blur(band, p.units(0.012)), color=(1.0, 1.0, 1.0), alpha=0.75 if style == "gold" else 0.5)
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
    """A word laid out as the game does (BoxingLettering.Draw)."""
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
        ("SUPERBOKS!", "gold", None, 170), ("RAUNDI 1", "white", (1.0, 1.0, 1.0), 110), ("RRËZIM!", "white", (1.0, 1.0, 1.0), 130),
        ("NOKAUT!", "gold", None, 150), ("FITOVE!", "gold", None, 140), ("HUMBE", "white", (1.0, 0.45, 0.4), 120),
        ("LEKA  DOKTOR ERRËSIRA  SHQIPONJA", "white", (1.0, 1.0, 1.0), 70), ("0:58  1:00  3/12", "white", (1.0, 1.0, 1.0), 80),
        ("KUNDËRGODITJE!  BLLOK!  SHMANGIE!", "white", (1.0, 0.85, 0.3), 70), ("ABCÇDEFGHIJKLMNOPQRSTUVWXYZ", "white", (1.0, 1.0, 1.0), 64),
        ("0123456789 ? . , : - + / ' *", "gold", None, 64),
    ]
    rendered = []
    for text, style, tint, h in lines:
        im = word_image(text, style, h, images, metrics, bounce=0.02)
        if tint is not None:
            a = np.asarray(im).astype(np.float32)
            a[..., :3] *= np.asarray(tint, np.float32)
            im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
        rendered.append(im)
    width = max(im.width for im in rendered) + 80
    height = sum(im.height + 24 for im in rendered) + 60
    g = np.linspace(0, 1, height)[:, None]
    bg = (np.array([70, 120, 210]) * (1 - g) + np.array([25, 22, 60]) * g).astype(np.uint8)
    page = Image.fromarray(np.dstack([np.broadcast_to(bg[:, None, :], (height, width, 3)),
                                      np.full((height, width), 255, np.uint8)]).astype(np.uint8), "RGBA")
    y = 30
    for im in rendered:
        page.alpha_composite(im, (40, y))
        y += im.height + 24
    page.convert("RGB").save(path)
    print(f"  preview -> {path}")


def main():
    ap = argparse.ArgumentParser(description="Superboks!'s lettering")
    ap.add_argument("--preview", action="store_true")
    args = ap.parse_args()
    out = os.path.join(HERE, "out")
    os.makedirs(out, exist_ok=True)
    if args.preview:
        preview(os.path.join(out, "lettering.png"))


if __name__ == "__main__":
    main()
