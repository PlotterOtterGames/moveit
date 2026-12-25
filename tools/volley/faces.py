"""Volejboll!'s faces and shirt numbers in one picture (2026-12-25), 8 x 8 tiles of 256: a row a kind of face (art/volley/players.py FACES), across it
looking, blinking, straining for the ball, glad, sorry; the last three columns the numbers on the backs. Plain and friendly like Dueli!'s, the eyes a
little bigger (they're read from further away). The picture can be painted over by hand.

python tools/volley/faces.py [--preview]   ->  Assets/Games/Volley/Art/volley_faces.png
"""
import importlib.util
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))


def load(name, *path):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, "..", *path))
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


rf = load("ring_faces", "ring", "faces.py")
rh = load("ring_hud", "ring", "hud.py")
ART = os.path.join(rf.REPO, "unity", "MoveItGames", "Assets", "Games", "Volley", "Art")
TILE = 256
INK, MOUTH, TONGUE, TEETH, BLUSH = (34, 24, 28), (112, 40, 44), (236, 104, 104), (255, 252, 246), (244, 116, 104)
BLACK, BROWN, LIGHT, BLOND, RED = (40, 30, 30), (88, 54, 36), (146, 96, 50), (196, 146, 70), (156, 72, 36)
# brow colour, a girl's or a boy's, a little of their own
KINDS = [(BROWN, 0, {}), (BROWN, 1, {}), (BLACK, 0, dict(brow=0.018)), (BLACK, 1, {}), (BLOND, 0, dict(wide=0.004)), (BLOND, 1, {}), (RED, 1, dict(freckles=True)), (LIGHT, 0, dict(brow=0.018, tilt=0.010))]
LOOK, BLINK, STRAIN, GLAD, SORRY = range(5)
NUMBERS = [7, 10, 4, 9, 1, 2, 3, 5, 6, 8, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24]


def face(kind, look):
    brow_c, girl, own = KINDS[kind]
    t = rf.Tile(TILE, INK)
    ex, ey, w, h = 0.074 + own.get("wide", 0), 0.000, 0.0265, 0.040 + 0.002 * girl
    brow, tilt, by = own.get("brow", 0.015 - 0.004 * girl), own.get("tilt", 0.0), 0.083 + 0.004 * girl
    # cheeks first: everything else goes over them
    for s in (-1, 1):
        for q in range(8):
            r = 1 - q / 8
            layer = Image.new("RGBA", t.im.size, (0, 0, 0, 0))
            a, b = t.p(s * 0.124 - 0.036 * r, -0.058 + 0.024 * r), t.p(s * 0.124 + 0.036 * r, -0.058 - 0.024 * r)
            ImageDraw.Draw(layer).ellipse([a, b], fill=BLUSH + (22,))
            t.im.alpha_composite(layer)
    t.d = ImageDraw.Draw(t.im)
    if own.get("freckles"):
        for x, y in ((0.052, -0.050), (0.072, -0.066), (0.090, -0.046)):
            for s in (-1, 1):
                t.oval(s * x, y, 0.0042, 0.0042, (206, 128, 92))
    for s in (-1, 1):
        x = s * ex
        if look in (LOOK, STRAIN, SORRY):
            hh = h * (1.10 if look == STRAIN else 0.94 if look == SORRY else 1.0)
            t.oval(x, ey, w, hh, INK)
            t.oval(x + w * 0.22, ey + hh * 0.36, w * 0.34, hh * 0.27, (255, 255, 255))
            t.oval(x - w * 0.26, ey - hh * 0.42, w * 0.18, hh * 0.13, (170, 160, 172))
            if girl:
                t.line([(x + s * w * 0.62, ey + hh * 0.66), (x + s * w * 1.45, ey + hh * 1.02)], 0.0085, taper=0.4)
        elif look == BLINK:
            t.line([(x - w * 1.15, ey + h * 0.06), (x, ey - h * 0.26), (x + w * 1.15, ey + h * 0.06)], 0.0115, taper=0.25)
        else:
            t.line([(x - w * 1.25, ey - h * 0.22), (x, ey + h * 0.46), (x + w * 1.25, ey - h * 0.22)], 0.0130, taper=0.25)
        # brows: up when glad, drawn together over an effort, up in the middle when sorry
        y, k = by, tilt
        if look == STRAIN:
            y, k = by + 0.012, 0.016
        elif look == GLAD:
            y, k = by + 0.016, -0.004
        elif look == SORRY:
            y, k = by + 0.002, -0.030
        t.line([(s * (ex - 0.032), y - k * 0.5), (s * ex, y + 0.006), (s * (ex + 0.032), y + k * 0.5 - 0.004)], brow, brow_c, taper=0.4)
    m = -0.108
    if look in (LOOK, BLINK):
        t.line([(-0.036, m + 0.013), (0, m - 0.002), (0.036, m + 0.013)], 0.0100, MOUTH, taper=0.2)
    elif look == STRAIN:
        t.oval(0, m - 0.008, 0.026, 0.031, MOUTH)
        t.oval(0, m - 0.024, 0.017, 0.013, TONGUE)
    elif look == GLAD:
        t.oval(0, m + 0.020, 0.054, 0.058, MOUTH, a0=180, a1=360)
        t.oval(0, m - 0.018, 0.030, 0.018, TONGUE)
        t.oval(0, m + 0.0205, 0.048, 0.013, TEETH, a0=180, a1=360)
    else:
        t.line([(-0.030, m - 0.014), (0, m + 0.002), (0.030, m - 0.014)], 0.0100, MOUTH, taper=0.2)
    return t.done()


def number(n):
    S = 4
    im = Image.new("L", (TILE * S, TILE * S), 0)
    s = str(n)
    f = rh.font(190 * S if len(s) == 1 else 158 * S, 900)
    x0, y0, x1, y1 = f.getbbox(s)
    ImageDraw.Draw(im).text(((TILE * S - (x1 - x0)) / 2 - x0, (TILE * S - (y1 - y0)) / 2 - y0), s, font=f, fill=255)
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(4 * S))).astype(np.float32) / 255
    a = np.clip((a - 0.5) * 7 + 0.5, 0, 1)
    a = Image.fromarray((a * 255).astype(np.uint8)).resize((TILE, TILE), Image.LANCZOS)
    return Image.merge("RGBA", (*[Image.new("L", a.size, 255)] * 3, a))


def main():
    os.makedirs(ART, exist_ok=True)
    sheet = Image.new("RGBA", (TILE * 8, TILE * 8), (0, 0, 0, 0))
    for r in range(len(KINDS)):
        for c in range(5):
            sheet.paste(face(r, c), (c * TILE, r * TILE))
        for c in range(3):
            sheet.paste(number(NUMBERS[r * 3 + c]), ((5 + c) * TILE, r * TILE))
    sheet.save(os.path.join(ART, "volley_faces.png"))
    if "--preview" in sys.argv:
        out = os.path.join(HERE, "out")
        os.makedirs(out, exist_ok=True)
        back = Image.new("RGBA", sheet.size, (236, 184, 148, 255))
        back.alpha_composite(sheet)
        back.convert("RGB").resize((1024, 1024), Image.LANCZOS).save(os.path.join(out, "faces.png"))


if __name__ == "__main__":
    main()
