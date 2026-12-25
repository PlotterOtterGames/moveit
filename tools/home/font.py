"""Tundu's own typeface for the home screen, settings and messages (2026-12-25): Inter (OFL 1.1, as it comes with Blender) with every corner rounded, so that words sit beside the logo's round
strokes. Each letter is drawn very large, its corners are taken round, its outline is traced again. One weight.
    python tools/home/font.py [--preview]      -> Assets/Shell/Resources/Home/TunduRounded.ttf (and its licence beside it)
OFL: a changed font may be shipped with the app under the same licence, under another name."""
import os
import sys

import cv2
import numpy as np
from contourpy import contour_generator
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "ring"))
import hud as rh  # noqa: E402  (where Inter is)

OUT = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Shell", "Resources", "Home")
EM, PX, WEIGHT = 2048, 1536, 690        # units an em, how large a letter is drawn to be traced
ROUND = 0.050                           # of an em
CHARS = "".join(chr(c) for c in range(32, 127)) + "ëËçÇéÉ’‘“”„«»‹›…–—·•°×✓←→↑↓€"


def field(ch, font, pad):
    """How much of the letter is where, its corners round (0 .. 1, soft at the edge), and where its origin is."""
    l, t, r, b = font.getbbox(ch, anchor="ls")
    if r <= l or b <= t:
        return None, 0, 0
    w, h = r - l + 2 * pad, b - t + 2 * pad
    im = Image.new("L", (w, h), 0)
    ImageDraw.Draw(im).text((pad - l, pad - t), ch, font=font, fill=255, anchor="ls")
    m = (np.asarray(im) > 127).astype(np.uint8)
    k = ROUND * PX
    dist = lambda q: cv2.distanceTransform(q, cv2.DIST_L2, cv2.DIST_MASK_PRECISE)
    for a in (k, k * 0.80, k * 0.62, k * 0.45):      # thin parts keep themselves with a smaller round
        core = (dist(m) > a).astype(np.uint8)
        soft = (dist(1 - core) <= a).astype(np.uint8) if core.any() else np.zeros_like(m)
        if a == k:
            out = soft
            continue
        lost = m & (1 - out)
        n, lab, box, _ = cv2.connectedComponentsWithStats(lost)
        for i in range(1, n):
            if box[i][4] > (k * k) * 0.42:       # more than a corner went: that part with the smaller round
                near = cv2.dilate((lab == i).astype(np.uint8), np.ones((3, 3), np.uint8), iterations=int(k * 0.6))
                out = out | (soft & near)
    hole = k * 0.35                               # the corners inside, a little
    out = (dist((dist(1 - out) > hole).astype(np.uint8) ^ 1) > hole).astype(np.uint8) if hole >= 1 else out
    return cv2.GaussianBlur(out.astype(np.float32), (0, 0), 2.2), pad - l, pad - t


def simple(p, eps):
    """Douglas-Peucker on a closed line."""
    q = cv2.approxPolyDP(p.astype(np.float32).reshape(-1, 1, 2), eps, True).reshape(-1, 2)
    return q


def trace(f, ox, oy):
    c = contour_generator(z=f)
    s = EM / PX
    lines = []
    for p in c.lines(0.5):
        if len(p) < 8:
            continue
        q = simple(p[:-1], 0.42)
        x, y = (q[:, 0] - ox + 0.0) * s, (oy - q[:, 1]) * s
        lines.append(np.stack([x, y], 1))
    return lines


def shifted_glyph(g, dx):
    g.coordinates.translate((dx, 0))
    g.recalcBounds(None)
    return g


def build():
    font = ImageFont.truetype(rh.FONT, PX)
    font.set_variation_by_axes([24, WEIGHT])
    names, cmap, glyphs, adv = [".notdef"], {}, {}, {}
    pen = TTGlyphPen(None)
    glyphs[".notdef"], adv[".notdef"] = pen.glyph(), (1000, 0)
    for ch in CHARS:
        n = "uni%04X" % ord(ch)
        f, ox, oy = field(ch, font, 40)
        pen = TTGlyphPen(None)
        left = 0
        if f is not None:
            lines = trace(f, ox, oy)
            for q in lines:
                area = 0.5 * np.sum(q[:, 0] * np.roll(q[:, 1], -1) - np.roll(q[:, 0], -1) * q[:, 1])
                # (outer lines clockwise in a TrueType font, holes the other way: inside a filled place or not)
                a, b = q[0], q[1]
                d = np.array([-(b - a)[1], (b - a)[0]]) / max(1e-6, np.hypot(*(b - a))) * 6
                m = (a + b) / 2 + d
                X, Y = m[0] * PX / EM + ox, oy - m[1] * PX / EM
                full_left = f[min(f.shape[0] - 1, max(0, int(round(Y)))), min(f.shape[1] - 1, max(0, int(round(X))))] > 0.5
                if full_left:           # (filled on its left: turn it round, TrueType wants it on the right)
                    q = q[::-1]
                pen.moveTo(tuple(int(round(v)) for v in q[0]))
                for v in q[1:]:
                    pen.lineTo(tuple(int(round(k)) for k in v))
                pen.closePath()
            left = int(round(min(q[:, 0].min() for q in lines)))
        wide = int(round(font.getlength(ch) * EM / PX))
        if ch == "-":      # (Inter draws it closer by kerning, which Unity's text doesn't do)
            cut = int(0.075 * EM)
            glyphs[n] = shifted_glyph(pen.glyph(), -cut)
            adv[n] = (wide - 2 * cut, left - cut)
            names.append(n)
            cmap[ord(ch)] = n
            continue
        glyphs[n], adv[n] = pen.glyph(), (wide, left)
        names.append(n)
        cmap[ord(ch)] = n
    fb = FontBuilder(EM, isTTF=True)
    fb.setupGlyphOrder(names)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics(adv)
    up, low = int(0.969 * EM), int(-0.242 * EM)
    fb.setupHorizontalHeader(ascent=up, descent=low)
    fb.setupNameTable({"familyName": "Tundu Rounded", "styleName": "Regular", "fullName": "Tundu Rounded", "psName": "TunduRounded-Regular", "version": "Version 1.0",
                       "copyright": "Copyright (c) 2016 The Inter Project Authors (https://github.com/rsms/inter); corners rounded for Tundu, 2026",
                       "licenseDescription": "This Font Software is licensed under the SIL Open Font License, Version 1.1.", "licenseInfoURL": "https://openfontlicense.org"})
    fb.setupOS2(sTypoAscender=up, sTypoDescender=low, sTypoLineGap=0, usWinAscent=up, usWinDescent=-low, sxHeight=int(0.546 * EM), sCapHeight=int(0.727 * EM), usWeightClass=700)
    fb.setupPost()
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "TunduRounded.ttf")
    fb.save(path)
    print("glyphs", len(names), "points", sum(len(g.coordinates) if g.numberOfContours > 0 else 0 for g in glyphs.values()), os.path.getsize(path) // 1024, "KB")
    return path


def preview(path):
    im = Image.new("RGB", (1500, 620), "#FFFDF7")
    d = ImageDraw.Draw(im)
    y = 20
    for t, s in (("Cilësimet  Luaj  Duart lart", 104), ("Qëndro drejt një çast  12:48  ÇË", 72), ("abcdefghijklmnopqrstuvwxyz ëç", 60), ("ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789", 52), ("Wi-Fi  I lidhur  ·  70 %  ← → ↑ ↓ ✓ ‹ › « » € × … ! ? & @ # ( )", 40), ("Një shkronjë është gabim: kontrollo kodin në kartë", 28)):
        d.text((24, y), t, font=ImageFont.truetype(path, s), fill="#141938")
        y += int(s * 1.42)
    os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
    im.save(os.path.join(HERE, "out", "font.png"))


if __name__ == "__main__":
    p = build()
    if "--preview" in sys.argv:
        preview(p)
