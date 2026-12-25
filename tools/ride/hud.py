"""Lunapark!'s screen as one sheet (2026-12-25), in Vrapo!'s hand (its numbers, its small white person, its plum edge): the balloons one has, what to do shown by the small person, stars, the
picture's white frame. The only word is the name; its "!" is a balloon.

motion-service-py/.venv/Scripts/python tools/ride/hud.py [--preview]  ->  Assets/Games/Arcade/Art/ride_ui.png, Scripts/RideSheet.cs
"""
import math
import os
import re
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "vrapo"))
import hud as vh  # noqa: E402
import logo  # noqa: E402
from hud import CORAL, CREAM, NIGHT, SKY, SUN, TEAL, WHITE, Ink, arrow, person  # noqa: E402

GAMES = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games")
GAME = os.path.join(GAMES, "Arcade")
W, H = 2048, 1024
RED, YELLOW, GREEN, GREY, WOOD = (242, 86, 74), (255, 192, 46), (76, 196, 120), (186, 192, 212), (214, 158, 100)
BOARD = (255, 201, 60)

logo.LETTERS.update({
    "L": ([[(0.04, 0.04), (0.04, 0.96), (0.50, 0.96)]], 0.50),
    "k": ([[(0.03, 0.04), (0.03, 0.98)], [(0.46, 0.44), (0.07, 0.74)], [(0.20, 0.66), (0.50, 0.98)]], 0.50),
    "F": ([[(0.52, 0.04), (0.04, 0.04), (0.04, 0.98)], [(0.04, 0.50), (0.42, 0.50)]], 0.52),
    "i": ([[(0.05, 0.43), (0.05, 0.98)], [(0.05, 0.10), (0.05, 0.11)]], 0.10),
    " ": ([], 0.16),
})


def name(word, height=300):
    """Vrapo!'s lettering; the last mark is a balloon over its dot."""
    from draw import INK, Piece, dilate, ellipse_pts, hexc
    gap, width = 0.215, 0.235
    body = word[:-1]
    adv = [logo.LETTERS[c][1] for c in body]
    total = sum(adv) + gap * (len(body) - 1) + 0.62
    ppt = height / 1.78
    w = int((total + 0.55) * ppt)
    w += w % 2
    p = Piece("logo", w, height, (0.27 * ppt, 0.24 * ppt), ppt)
    x, todo = 0.0, []
    for i, c in enumerate(body):
        strokes, a = logo.LETTERS[c]
        up = (-0.02, 0.03, -0.03, 0.02, -0.03, 0.02)[i % 6]
        tilt = math.radians((-4, 3, -3, 3, -3, 4)[i % 6])
        cx, cy = x + a / 2, 0.70
        turn = lambda q: (cx + (x + q[0] - cx) * math.cos(tilt) - (q[1] - cy) * math.sin(tilt), cy + up + (x + q[0] - cx) * math.sin(tilt) + (q[1] - cy) * math.cos(tilt))
        if strokes:
            todo.append([[turn(q) for q in s] for s in strokes])
        x += a + gap
    ys = (np.arange(p.H, dtype=np.float32) + 0.5) / p.H
    t = np.clip((ys - 0.12) / 0.62, 0, 1)[:, None, None]
    grad = np.broadcast_to(np.array(hexc(logo.SUN), np.float32) * (1 - t) + np.array(hexc(logo.ORANGE), np.float32) * t, (p.H, p.W, 3))
    # the balloon: its body, its knot, its string down to the dot
    bx, by, r = x + 0.20, 0.27, 0.30
    pts = []
    for k in range(72):
        a = 2 * math.pi * k / 72
        s = math.sin(a)
        rr = r * (1 - 0.10 * max(0, s))
        pts.append((bx + 0.03 + math.cos(a) * rr * 0.92, by + s * r * (1.12 if s > 0 else 1.0)))
    knot = [(bx + 0.02, by + r * 1.05), (bx - 0.06, by + r * 1.40), (bx + 0.08, by + r * 1.42)]
    string = [(bx + 0.01, by + r * 1.40), (bx - 0.03, by + r * 1.75), (bx + 0.01, 0.92)]
    p.paint(dilate(p.line_mask(string, 0.045), p.units(0.045)), color=INK)
    for strokes in reversed(todo):
        m = np.clip(np.max([p.line_mask(s, width) for s in strokes], 0), 0, 1)
        depth = int(p.units(0.065))
        edge = np.zeros_like(m)
        for k in range(1, depth + 1, max(1, depth // 10)):
            edge = np.maximum(edge, logo.shifted(m, k, k // 3))
        p.paint(dilate(np.maximum(m, edge), p.units(0.050)), color=INK)
        p.paint(edge, color=hexc("#C2501E"))
        p.paint(m, color=grad)
        p.paint(np.clip(m - logo.shifted(m, int(p.units(0.042)), int(p.units(0.026))), 0, 1), color=(1.0, 0.98, 0.85), alpha=0.75)
    p.paint(p.line_mask(string, 0.045), color=hexc("#FFF6E4"))
    p.shape(knot, color=hexc("#F4604F"), outline=0.05, shade=0.0)
    p.shape(pts, color=hexc("#F4604F"), outline=0.055, shade=0.22, shade_radius=r * 0.8)
    p.shape(ellipse_pts(bx - 0.09, by - 0.10, 0.055, 0.085, 24), color=(1, 1, 1), outline=0.0)
    p.shape(ellipse_pts(bx + 0.01, 0.95, 0.105, 0.105, 32), color=hexc(logo.ORANGE), outline=0.05, shade=0.0)
    from draw import SS
    pre = np.dstack([p.P, p.A])
    small = pre.reshape(p.H // SS, SS, p.W // SS, SS, 4).mean((1, 3))
    small[..., :3] /= np.maximum(small[..., 3:], 1e-4)
    return vh.trim(Image.fromarray((np.clip(small, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA"))


def balloon_on(i, cx, cy, k, c, string=True):
    pts = []
    for q in range(60):
        a = 2 * math.pi * q / 60
        s = math.sin(a)
        r = 34 * k * (1 - 0.10 * max(0, s))
        pts.append((cx + math.cos(a) * r, cy + s * (42 if s > 0 else 38) * k))
    if string:
        i.line([(cx, cy + 48 * k), (cx - 4 * k, cy + 60 * k), (cx + 2 * k, cy + 70 * k)], 5 * k, WHITE)
    i.shape(pts, c)
    i.shape([(cx, cy + 36 * k), (cx - 9 * k, cy + 50 * k), (cx + 9 * k, cy + 50 * k)], c)
    i.dot(cx - 12 * k, cy - 16 * k, 7 * k, WHITE, 10 * k)


def balloon(c):
    i = Ink(100, 136)
    balloon_on(i, 50, 52, 1.0, c)
    return i.done(cut=True)


def big_on(i, cx, cy, k):
    """The striped one."""
    for q in range(-3, 4):
        pts = []
        for a in np.linspace(-90, 90, 24):
            s, c = math.sin(math.radians(a)), math.cos(math.radians(a))
            pts.append((cx + math.sin(math.radians(q * 25.7 - 12.9)) * 38 * k * c, cy + s * 42 * k))
        for a in np.linspace(90, -90, 24):
            s, c = math.sin(math.radians(a)), math.cos(math.radians(a))
            pts.append((cx + math.sin(math.radians(q * 25.7 + 12.9)) * 38 * k * c, cy + s * 42 * k))
        i.shape(pts, CORAL if q % 2 else SUN)


def figures():
    out = {}
    w, h, over = 200, 250, 50

    def make(n, draw, w=w, h=h):
        i = Ink(w, h, over)
        draw(i)
        out[n] = i.done()

    def pop(i, side=1):
        person(i, 100 - side * 26, 180, 138, 66, [(-34, 58), (62, 132)] if side > 0 else [(-62, 132), (34, 58)], [(-14, 4), (14, 4)], elbows=None)
        balloon_on(i, 100 + side * 62, 24, 0.86, CORAL, string=False)
    make("Pop", pop)
    make("PopLeft", lambda i: pop(i, -1))

    def big(i):
        person(i, 100, 184, 128, 62, [(-32, 150), (32, 150)], [(-14, 4), (14, 4)], elbows=[(-38, 112), (38, 112)], k=0.94)
        big_on(i, 100, -2, 0.82)
    make("Big", big)

    def duck(i):
        for q in range(5):
            i.box(14 + q * 34.4, 40, 14 + (q + 1) * 34.4, 62, 1, CORAL if q % 2 == 0 else CREAM)
        person(i, 100, 184, 88, 30, [(-42, 34), (42, 34)], [(-26, 4), (26, 4)], knees=[(-46, 38), (46, 38)])
    make("Duck", duck)

    def shape(i):
        i.box(8, -36, 192, 150, 26, BOARD)
        person(i, 100, 186, 140, 70, [(-62, 168), (62, 168)], [(-14, 4), (14, 4)], k=1.0)
    make("Shape", shape)
    make("Hands", lambda i: person(i, 100, 180, 140, 66, [(-42, 172), (42, 172)], [(-14, 4), (14, 4)], elbows=[(-38, 122), (38, 122)]))
    make("Stand", lambda i: vh.stand(i, x=100))

    def come(i):
        i.box(50, 0, 150, 60, 9, SKY)
        i.dot(100, 7, 4, NIGHT)
        person(i, 100, 186, 92, 44, [(-22, 38), (22, 38)], [(-10, 3), (10, 3)], k=0.65)
    make("Come", come)
    return out


def star(on):
    i = Ink(120, 120)
    pts = [(60 + math.sin(math.pi * k / 5) * (46 if k % 2 == 0 else 23), 62 - math.cos(math.pi * k / 5) * (46 if k % 2 == 0 else 23)) for k in range(10)]
    # (round corners: a fat line round it in its own colour)
    c = SUN if on else (232, 226, 240)
    i.shape(pts, c)
    i.line(pts + pts[:1], 11, c)
    return i.done(cut=True)


def crown():
    i = Ink(130, 100)
    pts = [(20, 82), (14, 30), (42, 52), (65, 16), (88, 52), (116, 30), (110, 82)]
    i.shape(pts, SUN)
    i.line(pts + pts[:1], 7, SUN)
    for x, y in ((14, 28), (65, 14), (116, 28)):
        i.dot(x, y, 8, CORAL)
    return i.done(cut=True)


def flag():
    i = Ink(96, 120)
    i.line([(22, 16), (22, 108)], 9, CREAM)
    i.dot(22, 13, 8, SUN)
    i.shape([(27, 20), (88, 42), (27, 66)], TEAL)
    return i.done(cut=True)


def ticket():
    """The ride's number stands on it."""
    i = Ink(190, 126)
    i.box(10, 12, 180, 114, 16, CORAL)
    i.box(24, 26, 166, 100, 8, (255, 128, 108))
    im = i.done(edge=6)
    a = np.asarray(im).copy()
    y, x = np.mgrid[0:a.shape[0], 0:a.shape[1]]
    for cx in (6, 184):
        r = np.hypot(x - cx, y - 63)
        a[..., 3] = np.minimum(a[..., 3], (np.clip(r - 15, 0, 1) * 255).astype(np.uint8))
        ring = (r > 15) & (r < 22)
        a[ring, :3] = NIGHT
    return Image.fromarray(a, "RGBA")


def seat(n, on=True):
    """One or two who ride."""
    i = Ink(150, 120)
    for k, x in enumerate((75,) if n == 1 else (47, 103)):
        c = (RED, YELLOW)[k]
        i.dot(x, 34, 19, c)
        i.shape([(x - 27, 104), (x - 25, 78), (x - 12, 62), (x + 12, 62), (x + 25, 78), (x + 27, 104)], c)
        i.line([(x - 20, 80), (x - 11, 70), (x + 11, 70), (x + 20, 80)], 14, c)
    return i.done(cut=True)


def round_button(word):
    i = Ink(110, 110)
    i.dot(55, 55, 43, CREAM)
    f = vh.bh.rh.font(46 * vh.S, 800)
    i.d.text((55 * vh.S, 55 * vh.S), word, font=f, fill=NIGHT + (255,), anchor="mm")
    return i.done(cut=True)


def chevron():
    i = Ink(60, 90)
    i.line([(20, 20), (40, 45), (20, 70)], 13, WHITE)
    return i.done(cut=True)


def tick():
    i = Ink(80, 80)
    i.dot(40, 40, 30, GREEN)
    i.line([(26, 41), (36, 51), (55, 30)], 9, WHITE)
    return i.done(edge=5, cut=True)


def pill():
    i = Ink(120, 90)
    i.box(8, 8, 112, 82, 37, WHITE)
    return i.done(edge=6)


def soft_box():
    """The picture's frame: white paper with a shade (nine pieces)."""
    from PIL import ImageDraw, ImageFilter
    n, k = 120, 4
    a = Image.new("L", (n * k, n * k), 0)
    ImageDraw.Draw(a).rounded_rectangle((24 * k, 24 * k, (n - 24) * k, (n - 24) * k), radius=7 * k, fill=255)
    sh = a.filter(ImageFilter.GaussianBlur(9 * k))
    sh = np.roll(np.asarray(sh).astype(np.float32) / 255 * 0.42, 5 * k, 0)
    m = np.asarray(a).astype(np.float32) / 255
    al = np.maximum(m, sh)
    rgb = np.array(NIGHT, np.float32) * (1 - m[..., None]) + np.array((255, 252, 246), np.float32) * m[..., None]
    im = Image.fromarray(np.dstack([rgb, al * 255]).clip(0, 255).astype(np.uint8), "RGBA")
    return im.resize((n, n), Image.LANCZOS)


def digits():
    """Vrapo!'s, off its sheet."""
    run = os.path.join(GAMES, "Runner")
    sheet = Image.open(os.path.join(run, "Art", "vrapo_ui.png")).convert("RGBA")
    out = {}
    for m in re.findall(r"RunnerPicture Digit(\d) = new RunnerPicture\((\d+), (\d+), (\d+), (\d+)\)", open(os.path.join(run, "Scripts", "RunnerSheet.cs"), encoding="utf-8").read()):
        d, x, y, w, h = (int(v) for v in m)
        out[f"Digit{d}"] = sheet.crop((x, y, x + w, y + h))
    return out


def main():
    sp = figures()
    sp.update(digits())
    sp.update(LogoSq=name("Lunapark!", 330), LogoEn=name("Fun Fair!", 330), Balloon=balloon(CORAL), BalloonRed=balloon(RED), BalloonYellow=balloon(YELLOW), StarOn=star(True), StarOff=star(False), Crown=crown(), Flag=flag(),
              Ticket=ticket(), One=seat(1), Two=seat(2), Ok=round_button("OK"), Chevron=chevron(), Tick=tick(), Pill=pill(), Paper=soft_box(), White=Image.new("RGBA", (24, 24), (255, 255, 255, 255)))
    sheet, at, rows, y, gap = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}, [], 0, 8
    for n, im in sorted(sp.items(), key=lambda kv: (-kv[1].height, -kv[1].width)):
        row = next((r for r in rows if r[2] + im.width <= W and im.height <= r[1]), None)
        if row is None:
            row = [y, im.height, 0]
            rows.append(row)
            y += im.height + gap
            if y > H + gap:
                raise SystemExit(f"the sheet is full at {n}")
        sheet.paste(im, (row[2], row[0]))
        at[n] = (row[2], row[0], im.width, im.height)
        row[2] += im.width + gap
    print("used", y, "of", H)
    vh.bleed(sheet).save(os.path.join(GAME, "Art", "ride_ui.png"))
    L = ["// Written by tools/ride/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Arcade", "{", "    /// <summary>A picture on the ride's sheet (ride_ui.png): its place there and its size on a 1080 screen.</summary>",
         "    public readonly struct RidePicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;", "        public RidePicture(int x, int y, int w, int h)", "        {",
         f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {H}f, w / {W}f, h / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "", "    public static class RideSheet", "    {"]
    for n in sorted(at):
        L.append("        public static readonly RidePicture {} = new RidePicture({}, {}, {}, {});".format(n, *at[n]))
    L.append("        public static readonly RidePicture[] Digits = { " + ", ".join(f"Digit{i}" for i in range(10)) + " };")
    L.append("        public static RidePicture Logo => CommonStrings.Albanian ? LogoSq : LogoEn;")
    L += ["    }", "}", ""]
    open(os.path.join(GAME, "Scripts", "RideSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(L))
    if "--preview" in sys.argv:
        os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
        b = Image.new("RGBA", (W, y), (120, 190, 120, 255))
        b.alpha_composite(sheet.crop((0, 0, W, y)))
        b.convert("RGB").save(os.path.join(HERE, "out", "sheet.png"))


if __name__ == "__main__":
    main()
