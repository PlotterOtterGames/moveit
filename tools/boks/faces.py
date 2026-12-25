"""Boks!'s faces (2026-12-25), 8 x 16 tiles of 256: a row a person as art/boks/boxers.py PEOPLE has them, across it: looking, blinking, hit, glad, punching,
sorry, dizzy (the last column is free). The same friendly faces as Volejboll!'s and Dueli!'s people. The picture can be painted over by hand.

python tools/boks/faces.py [--preview]   ->  Assets/Games/Ring/Art/boks_faces.png
"""
import importlib.util
import math
import os
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("ring_faces", os.path.join(HERE, "..", "ring", "faces.py"))
rf = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rf)
ART = os.path.join(rf.REPO, "unity", "MoveItGames", "Assets", "Games", "Ring", "Art")
TILE = 256
INK, MOUTH, TONGUE, TEETH, BLUSH = (34, 24, 28), (112, 40, 44), (236, 104, 104), (255, 252, 246), (244, 116, 104)
BLACK, BROWN, LIGHT, BLOND, RED, GREY = (40, 30, 30), (88, 54, 36), (146, 96, 50), (196, 146, 70), (156, 72, 36), (150, 146, 156)
LOOK, BLINK, HIT, GLAD, PUNCH, SORRY, DIZZY = range(7)
# brows' colour, a girl's or a boy's, what is their own: tilt = brows drawn down to the nose (a hard look), lid = eyes half shut
PEOPLE = [
    ("You", BROWN, 0, {}), ("You2", BROWN, 1, {}),
    ("Arta", BLOND, 1, {}), ("Beni", LIGHT, 0, dict(freckles=True)), ("Mira", BLACK, 1, dict(tilt=0.008)), ("Dritan", BLACK, 0, dict(brow=0.019, tilt=0.014)),
    ("Sara", RED, 1, dict(freckles=True)), ("Genti", BLACK, 0, dict(wide=0.003)), ("Lori", RED, 0, dict(tilt=0.010, smirk=True)), ("Goni", BROWN, 0, dict(brow=0.019, tilt=0.018, stubble=True)),
    ("Elira", BLACK, 1, dict(tilt=0.012, smirk=True)), ("Toni", BLACK, 0, dict(brow=0.018, tilt=0.014)), ("Kampioni", BLACK, 0, dict(brow=0.021, tilt=0.022, flat=True)), ("Mbreti", GREY, 0, dict(brow=0.023, tilt=0.018, moustache=True, flat=True)),
]


def soft(t, x, y, rx, ry, colour, alpha, steps=8):
    for q in range(steps):
        r = 1 - q / steps
        layer = Image.new("RGBA", t.im.size, (0, 0, 0, 0))
        ImageDraw.Draw(layer).ellipse([t.p(x - rx * r, y + ry * r), t.p(x + rx * r, y - ry * r)], fill=colour + (alpha,))
        t.im.alpha_composite(layer)
    t.d = ImageDraw.Draw(t.im)


def face(who, look):
    _, brow_c, girl, own = who
    t = rf.Tile(TILE, INK)
    ex, ey, w, h = 0.074 + own.get("wide", 0), 0.000, 0.0270, 0.0405 + 0.002 * girl
    brow, tilt, by = own.get("brow", 0.016 - 0.004 * girl), own.get("tilt", 0.0), 0.084 + 0.004 * girl
    for s in (-1, 1):
        soft(t, s * 0.124, -0.058, 0.036, 0.024, BLUSH, 22 if look != HIT else 34)
    if own.get("stubble"):
        soft(t, 0, -0.150, 0.110, 0.060, (70, 50, 46), 10)
    if own.get("freckles"):
        for x, y in ((0.052, -0.050), (0.072, -0.066), (0.090, -0.046)):
            for s in (-1, 1):
                t.oval(s * x, y, 0.0042, 0.0042, (206, 128, 92))
    for s in (-1, 1):
        x = s * ex
        if look in (LOOK, PUNCH, SORRY):
            hh = h * (0.92 if look == PUNCH else 0.94 if look == SORRY else 1.0)
            t.oval(x, ey, w, hh, INK)
            t.oval(x + w * 0.22, ey + hh * 0.36, w * 0.34, hh * 0.27, (255, 255, 255))
            t.oval(x - w * 0.26, ey - hh * 0.42, w * 0.18, hh * 0.13, (170, 160, 172))
            if girl:
                t.line([(x + s * w * 0.62, ey + hh * 0.66), (x + s * w * 1.45, ey + hh * 1.02)], 0.0085, taper=0.4)
        elif look == BLINK:
            t.line([(x - w * 1.15, ey + h * 0.06), (x, ey - h * 0.26), (x + w * 1.15, ey + h * 0.06)], 0.0115, taper=0.25)
        elif look == HIT:
            t.line([(x + s * w * 1.05, ey + h * 0.62), (x - s * w * 0.95, ey)], 0.0140)
            t.line([(x - s * w * 0.95, ey), (x + s * w * 1.05, ey - h * 0.62)], 0.0140)
        elif look == DIZZY:
            pts = []
            for q in range(34):
                a, r = q * 0.42 * s, 0.0035 + 0.030 * q / 33
                pts.append((x + r * math.cos(a), ey + r * math.sin(a)))
            t.line(pts, 0.0078)
        else:
            t.line([(x - w * 1.25, ey - h * 0.22), (x, ey + h * 0.46), (x + w * 1.25, ey - h * 0.22)], 0.0130, taper=0.25)
        y, k = by, tilt
        if look == PUNCH:
            y, k = by - 0.010, max(tilt, 0.010) + 0.016
        elif look == GLAD:
            y, k = by + 0.016, -0.004
        elif look in (SORRY, DIZZY):
            y, k = by + 0.004, -0.030
        elif look == HIT:
            y, k = by - 0.006, 0.014
        # (k > 0: the inner end low)
        t.line([(s * (ex - 0.034), y - k * 0.75), (s * ex, y + 0.005), (s * (ex + 0.034), y + k * 0.35 - 0.004)], brow, brow_c, taper=0.4)
    m = -0.108
    if own.get("moustache"):
        for s in (-1, 1):
            t.line([(0, m + 0.030), (s * 0.030, m + 0.030), (s * 0.062, m + 0.014), (s * 0.080, m + 0.028)], 0.021, GREY, taper=0.75)
        m -= 0.012
    if look in (LOOK, BLINK):
        if own.get("flat"):
            t.line([(-0.028, m + 0.002), (0, m + 0.003), (0.028, m + 0.002)], 0.0100, MOUTH, taper=0.2)
        elif own.get("smirk"):
            t.line([(-0.026, m + 0.003), (0.008, m), (0.038, m + 0.019)], 0.0100, MOUTH, taper=0.2)
        else:
            t.line([(-0.036, m + 0.013), (0, m - 0.002), (0.036, m + 0.013)], 0.0100, MOUTH, taper=0.2)
    elif look == HIT:
        t.oval(0.004, m - 0.004, 0.024, 0.027, MOUTH)
        t.oval(0.004, m - 0.018, 0.016, 0.011, TONGUE)
    elif look == PUNCH:  # teeth together
        t.oval(0, m, 0.036, 0.019, MOUTH)
        t.oval(0, m, 0.030, 0.0125, TEETH)
        t.line([(-0.028, m), (0.028, m)], 0.0040, MOUTH)
    elif look == GLAD:
        t.oval(0, m + 0.020, 0.054, 0.058, MOUTH, a0=180, a1=360)
        t.oval(0, m - 0.018, 0.030, 0.018, TONGUE)
        t.oval(0, m + 0.0205, 0.048, 0.013, TEETH, a0=180, a1=360)
    elif look == DIZZY:
        t.line([(-0.036, m), (-0.018, m + 0.010), (0, m), (0.018, m - 0.010), (0.036, m)], 0.0100, MOUTH, taper=0.2)
    else:
        t.line([(-0.030, m - 0.014), (0, m + 0.002), (0.030, m - 0.014)], 0.0100, MOUTH, taper=0.2)
    return t.done()


def main():
    os.makedirs(ART, exist_ok=True)
    sheet = Image.new("RGBA", (TILE * 8, TILE * 16), (0, 0, 0, 0))
    for r, who in enumerate(PEOPLE):
        for c in range(7):
            sheet.paste(face(who, c), (c * TILE, r * TILE))
    sheet.save(os.path.join(ART, "boks_faces.png"))
    if "--preview" in sys.argv:
        out = os.path.join(HERE, "out")
        os.makedirs(out, exist_ok=True)
        back = Image.new("RGBA", sheet.size, (236, 184, 148, 255))
        back.alpha_composite(sheet)
        back.convert("RGB").resize((896, 1792), Image.LANCZOS).crop((0, 0, 784, 1568)).save(os.path.join(out, "faces.png"))


if __name__ == "__main__":
    main()
