"""Vrapo!'s screen as one sheet (2026-12-23). What to do is shown, not written: a small person who does the move. The only word is the game's name.
The run shows two numbers: the eggs one has (they are what saves one from a bump) and the metres.

The numbers: Inter (OFL), as it comes with Blender, painted by tools/blade/hud.py's hand, outlined in the plum of the old title. The name: logo.py.
python tools/vrapo/hud.py [--preview]  ->  Assets/Games/Runner/Art/vrapo_ui.png and Scripts/RunnerSheet.cs
"""
import importlib.util
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("blade_hud", os.path.join(HERE, "..", "blade", "hud.py"))
bh = importlib.util.module_from_spec(spec)
spec.loader.exec_module(bh)
sys.path.insert(0, HERE)
import logo  # noqa: E402
S, down, bleed, call, trim = bh.S, bh.down, bh.bleed, bh.call, bh.trim
GAME = os.path.join(bh.rh.REPO, "unity", "MoveItGames", "Assets", "Games", "Runner")
W, H = 1024, 1536
TEAL = (46, 196, 182)
NIGHT, SUN, CORAL, WHITE, CREAM, SKY = (59, 38, 71), (255, 201, 60), (255, 90, 78), (255, 255, 255), (255, 250, 238), (120, 205, 245)
EDGE = 7        # the dark line round everything: it reads on sand, grass and sky


class Ink:
    """Shapes in flat colours; the dark edge goes round all of them together."""

    def __init__(self, w, h, over=0):
        self.w, self.h, self.o = w, h, over
        self.im = Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def line(self, pts, width, c):
        p = [(x * S, (y + self.o) * S) for x, y in pts]
        r = width * S / 2
        self.d.line(p, fill=c + (255,), width=int(width * S), joint="curve")
        for x, y in p:
            self.d.ellipse((x - r, y - r, x + r, y + r), fill=c + (255,))

    def dot(self, x, y, r, c, ry=None):
        ry = ry or r
        y += self.o
        self.d.ellipse(((x - r) * S, (y - ry) * S, (x + r) * S, (y + ry) * S), fill=c + (255,))

    def shape(self, pts, c):
        self.d.polygon([(x * S, (y + self.o) * S) for x, y in pts], fill=c + (255,))

    def box(self, x0, y0, x1, y1, r, c):
        self.d.rounded_rectangle((x0 * S, (y0 + self.o) * S, x1 * S, (y1 + self.o) * S), radius=r * S, fill=c + (255,))

    def done(self, edge=EDGE, cut=False):
        a = np.asarray(self.im).astype(np.float32)
        m = a[..., 3] / 255
        k = 2 * edge * S + 1
        fat = cv2.dilate(m, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k)))
        fat = cv2.GaussianBlur(fat, (0, 0), S * 0.6)
        rgb = np.array(NIGHT, np.float32) * (1 - m[..., None]) + a[..., :3] * m[..., None]
        out = down(Image.fromarray(np.dstack([rgb, fat * 255]).clip(0, 255).astype(np.uint8), "RGBA"))
        return trim(out) if cut else out


FW, FH, OVER = 170, 226, 26     # a figure's picture, room over its raised hands; its feet stand at y 180 + OVER


def person(ink, x, foot, head, hip, hands, feet, knees=None, elbows=None, c=WHITE, k=1.0):
    """A body: head and hip heights over the feet, hands, feet (from the middle). All in the same few thick strokes."""
    t = 19 * k
    neck = head + 25 * k
    ink.line([(x, foot - neck_h) for neck_h in (hip, head - 34 * k)], 30 * k, c)
    ink.dot(x, foot - head, 21 * k, c)
    for i, (hx, hy) in enumerate(hands):
        s = -1 if i == 0 else 1
        e = elbows[i] if elbows else None
        sh = (x + s * 13 * k, foot - (head - 36 * k))
        ink.line([sh] + ([(x + e[0], foot - e[1])] if e else []) + [(x + hx, foot - hy)], t * 0.86, c)
    for i, (fx, fy) in enumerate(feet):
        s = -1 if i == 0 else 1
        n = knees[i] if knees else None
        ink.line([(x + s * 8 * k, foot - hip)] + ([(x + n[0], foot - n[1])] if n else []) + [(x + fx, foot - fy)], t, c)


def stand(ink, x=85, foot=180, c=WHITE, k=1.0):
    person(ink, x, foot, 140 * k, 66 * k, [(-33 * k, 58 * k), (33 * k, 58 * k)], [(-14 * k, 4), (14 * k, 4)], c=c, k=k)


def arrow(ink, x, y, way, c=SUN, k=1.0):
    """A fat arrow head with a short tail; way in degrees (0 right, 90 up)."""
    a = math.radians(way)
    f = lambda u, v: (x + (u * math.cos(a) - v * math.sin(a)) * k, y - (u * math.sin(a) + v * math.cos(a)) * k)
    ink.shape([f(26, 0), f(-2, 26), f(-2, 10), f(-24, 10), f(-24, -10), f(-2, -10), f(-2, -26)], c)


def figures():
    out = {}

    def make(name, draw, w=FW, h=FH):
        ink = Ink(w, h, OVER)
        draw(ink)
        out[name] = ink.done()
    make("Stand", stand)
    make("Hands", lambda i: person(i, 85, 180, 140, 66, [(-38, 172), (38, 172)], [(-14, 4), (14, 4)], elbows=[(-36, 122), (36, 122)]))
    make("JumpLow", lambda i: person(i, 85, 180, 112, 46, [(-44, 52), (44, 52)], [(-20, 4), (20, 4)], knees=[(-32, 32), (32, 32)]))

    def high(i):
        person(i, 85, 180, 158, 92, [(-44, 168), (44, 168)], [(-24, 34), (24, 34)], knees=[(-28, 66), (28, 66)], elbows=[(-34, 128), (34, 128)])
        i.line([(58, 178), (112, 178)], 8, SUN)
    make("JumpHigh", high)

    def low(i):
        person(i, 85, 180, 78, 26, [(-40, 28), (40, 28)], [(-24, 4), (24, 4)], knees=[(-44, 34), (44, 34)])
        arrow(i, 85, 42, -90, k=0.9)
    make("Duck", low)

    def step(i):
        person(i, 70, 180, 138, 66, [(-36, 76), (38, 82)], [(-34, 4), (34, 4)], knees=None)
        arrow(i, 138, 88, 0, k=0.95)
    make("Step", step)

    def telly(i, y=8):
        i.box(40, y, 130, y + 54, 9, SKY)
        i.dot(85, y + 7, 4, NIGHT)
    # come before the television; go back from it
    def come(i):
        telly(i)
        person(i, 85, 184, 88, 42, [(-21, 37), (21, 37)], [(-9, 3), (9, 3)], k=0.62)
    make("Come", come)

    def back(i):
        telly(i)
        person(i, 60, 184, 88, 42, [(-21, 37), (21, 37)], [(-9, 3), (9, 3)], k=0.62)
        arrow(i, 122, 134, -90, k=1.0)
    make("Back", back)

    def empty(i):
        telly(i)
    make("Telly", empty)

    def key(i):
        i.box(20, 60, 150, 170, 22, CREAM)
        i.line([(112, 92), (112, 124), (62, 124)], 12, NIGHT)
        i.shape([(44, 124), (70, 104), (70, 144)], NIGHT)
    make("Enter", key)

    def ok(i):
        # the round button in the middle of the box's remote
        f = bh.rh.font(74 * S, 800)
        i.dot(85, 115, 66, CREAM)
        i.d.text((85 * S, (115 + i.o) * S), "OK", font=f, fill=NIGHT + (255,), anchor="mm")
    make("Ok", ok)
    return out


def egg(w=92, h=112):
    i = Ink(w, h)
    n = 60
    pts = []
    for q in range(n):
        a = 2 * math.pi * q / n
        r = 34 * (1 + 0.13 * math.sin(a))
        pts.append((w / 2 + math.cos(a) * r, h / 2 + 2 + math.sin(a) * 44))
    i.shape(pts, CREAM)
    for x, y, r, c in ((34, 42, 8, TEAL), (58, 58, 9, CORAL), (36, 76, 9, TEAL), (62, 84, 5, CORAL), (56, 32, 5, CORAL)):
        i.dot(x, y, r, c, r * 1.1)
    return i.done(cut=True)


def flag(w=110, h=130):
    """The best run so far: a flag like those of the gate that stands there."""
    i = Ink(w, h)
    i.line([(26, 20), (26, 116)], 10, CREAM)
    i.dot(26, 16, 9, SUN)
    i.shape([(31, 24), (100, 48), (31, 74)], CORAL)
    return i.done(cut=True)


def bead(on):
    i = Ink(40, 40)
    i.dot(20, 20, 10, SUN if on else (208, 216, 232))
    return i.done(edge=5, cut=True)


def main():
    sp = figures()
    sp.update(Egg=egg(), Flag=flag(), Bead=bead(False), BeadOn=bead(True), LogoSq=trim(logo.draw("Vrapo!")), LogoEn=trim(logo.draw("Run!")))
    for c in "0123456789":
        sp["Digit" + c] = call(c, 118, face=WHITE, edge=NIGHT, rim=9, depth=5)
    sp["Metre"] = call("m", 84, face=WHITE, edge=NIGHT, rim=8, depth=5)
    w = Image.new("RGBA", (24, 24), (255, 255, 255, 255))
    sp["White"] = w
    sheet, at, rows, y, gap = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}, [], 0, 8
    for name, im in sorted(sp.items(), key=lambda kv: (-kv[1].height, -kv[1].width)):
        row = next((r for r in rows if r[2] + im.width <= W and im.height <= r[1]), None)
        if row is None:
            row = [y, im.height, 0]
            rows.append(row)
            y += im.height + gap
            if y > H + gap:
                raise SystemExit(f"the sheet is full at {name}")
        sheet.paste(im, (row[2], row[0]))
        at[name] = (row[2], row[0], im.width, im.height)
        row[2] += im.width + gap
    print("used", y, "of", H)
    art = os.path.join(GAME, "Art")
    bleed(sheet).save(os.path.join(art, "vrapo_ui.png"))
    lines = ["// Written by tools/vrapo/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Runner", "{",
             "    /// <summary>A picture on Vrapo!'s sheet (vrapo_ui.png): its place there and its size on a 1080 screen.</summary>",
             "    public readonly struct RunnerPicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;",
             "        public RunnerPicture(int x, int y, int w, int h)", "        {",
             f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {H}f, w / {W}f, h / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "",
             "    public static class RunnerSheet", "    {"]
    for n in sorted(at):
        lines.append("        public static readonly RunnerPicture {} = new RunnerPicture({}, {}, {}, {});".format(n, *at[n]))
    lines.append("        public static readonly RunnerPicture[] Digits = { " + ", ".join(f"Digit{i}" for i in range(10)) + " };")
    lines.append("        public static RunnerPicture Logo => CommonStrings.Albanian ? LogoSq : LogoEn;")
    lines += ["    }", "}", ""]
    open(os.path.join(GAME, "Scripts", "RunnerSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    if "--preview" in sys.argv:
        out = os.path.join(HERE, "out")
        os.makedirs(out, exist_ok=True)
        b = Image.new("RGBA", (W, y), (150, 205, 110, 255))
        b.alpha_composite(sheet.crop((0, 0, W, y)))
        b.convert("RGB").save(os.path.join(out, "sheet.png"))


if __name__ == "__main__":
    main()
