"""Zana!'s screen and small things of light as one sheet (2026-12-25): the wand (pictures of art/zana/wands.py), petals, golden stars, puffs, a bubble, the small person who
shows what to do, golden bells, the name. No words but the name.
motion-service-py/.venv/Scripts/python tools/zana/hud.py [--preview]   ->   Assets/Games/Fairy/Art/zana_ui.png and Scripts/ZanaSheet.cs"""
import importlib.util
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))


def load(name, path):
    s = importlib.util.spec_from_file_location(name, path)
    m = importlib.util.module_from_spec(s)
    s.loader.exec_module(m)
    return m


vh = load("vrapo_hud", os.path.join(REPO, "tools", "vrapo", "hud.py"))
logo = vh.logo
from draw import Piece, dilate, ellipse_pts, hexc  # noqa: E402
GAME = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Fairy")
W, H = 2048, 1536
INK, CREAM, GOLD, DEEP = (45, 30, 78), (255, 248, 226), (255, 206, 74), (232, 138, 28)
vh.NIGHT = INK
S = 4
# each sign its own colour, of the garden's flowers: one learns the shape, a small child the colour
SIGNS = {"Dash": ("#3E7FE6", "#2559B8"), "Bar": ("#F0563F", "#B93424"), "Vee": ("#13A79B", "#0B756F"), "Roof": ("#F59E16", "#BC6D06"), "Ring": ("#E8609A", "#B03A72"), "Bolt": ("#7A5BD8", "#5338A6")}


def pts(sign):
    """The sign's stroke in a box of -1 .. 1 (y down)."""
    a = np.linspace(0, 2 * math.pi, 73)
    return {"Dash": [(-1, 0), (1, 0)], "Bar": [(0, -1), (0, 1)], "Vee": [(-0.82, -0.72), (0, 0.80), (0.82, -0.72)], "Roof": [(-0.82, 0.72), (0, -0.80), (0.82, 0.72)],
            "Ring": [(0.86 * math.cos(q), 0.86 * math.sin(q)) for q in a], "Bolt": [(0.42, -1.0), (-0.52, 0.06), (0.52, -0.06), (-0.42, 1.0)]}[sign]


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def small(im):
    """Down to a quarter with its colours multiplied by what shows (no dark or light seam)."""
    a = np.asarray(im).astype(np.float32) / 255
    a[..., :3] *= a[..., 3:]
    h, w = a.shape[0] // S, a.shape[1] // S
    a = a[:h * S, :w * S].reshape(h, S, w, S, 4).mean((1, 3))
    a[..., :3] /= np.maximum(a[..., 3:], 1e-4)
    return Image.fromarray((a.clip(0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


def soft(n, f, colour=(255, 255, 255)):
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / n * 2 - 1
    a = np.clip(f(np.hypot(x, y), x, y), 0, 1)
    return Image.fromarray(np.dstack([np.full((n, n, 3), colour, np.uint8), (a * 255 + 0.5).astype(np.uint8)]), "RGBA")


def petal(w=60, h=92):
    """One petal, white with a warm root (the game colours it)."""
    y, x = np.mgrid[0:h * S, 0:w * S] + 0.5
    t, u = y / (h * S), x / (w * S) * 2 - 1
    wide = np.interp(t, [0, 0.03, 0.12, 0.35, 0.75, 1], [0, 0.42, 0.74, 0.92, 0.55, 0.06])
    notch = 0.07 * np.exp(-(u / 0.22) ** 2)
    m = np.clip((wide - np.abs(u)) * w * S / 2 / 1.5 + 0.5, 0, 1) * np.clip((t - notch) * h * S / 1.5, 0, 1) * np.clip((1 - t) * h * S / 1.5, 0, 1)
    g = 255 * (1 - 0.20 * t - 0.10 * np.exp(-(u / 0.10) ** 2) * t)
    return small(Image.fromarray(np.dstack([g, g, g, m * 255]).clip(0, 255).astype(np.uint8), "RGBA"))


def five(cx, cy, r, k=0.50, turn=0.0):
    return [(cx + math.sin(math.pi * i / 5 + turn) * r * (1 if i % 2 == 0 else k), cy - math.cos(math.pi * i / 5 + turn) * r * (1 if i % 2 == 0 else k)) for i in range(10)]


def spark(n=96):
    """A little golden star with round corners."""
    im = Image.new("RGBA", (n * S, n * S), (255, 190, 40, 0))
    P = [(x * S, y * S) for x, y in five(n / 2, n / 2 + 2, n * 0.36)]
    for wide, colour in ((15, (255, 246, 214)), (6, (255, 201, 48))):
        g = Image.new("RGBA", im.size, colour + (0,))
        d = ImageDraw.Draw(g)
        d.polygon(P, fill=colour + (255,))
        d.line(P + P[:2], fill=colour + (255,), width=wide * S, joint="curve")
        im.alpha_composite(g)
    a = np.asarray(im).astype(np.float32).copy()
    y = np.mgrid[0:n * S, 0:n * S][0] / (n * S)
    inner = (a[..., 2] < 120)[..., None]
    a[..., :3] = np.where(inner, np.array([255, 224, 92]) * (1 - y[..., None]) + np.array([255, 168, 24]) * y[..., None], a[..., :3])
    return small(Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA"))


def puff(n=120):
    """A ball of soft cloud: white, a little darker below (the game colours it)."""
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / n * 2 - 1
    d = np.minimum.reduce([np.hypot(x - a, y - b) / r for a, b, r in ((0, 0, 0.62), (-0.36, 0.10, 0.46), (0.36, 0.06, 0.46), (0.05, -0.32, 0.48), (-0.08, 0.34, 0.46))])
    a = np.clip((1 - d) / 0.22, 0, 1)
    g = 255 * (1 - 0.13 * np.clip(y + 0.3, 0, 1))
    return Image.fromarray(np.dstack([g, g, g, a * a * (3 - 2 * a) * 235]).clip(0, 255).astype(np.uint8), "RGBA")


def bubble(n=230):
    """A soap bubble with somebody in it."""
    y, x = (np.mgrid[0:n * 2, 0:n * 2] + 0.5) / (n * 2) * 2 - 1
    r = np.hypot(x, y) / 0.96
    rim = np.clip((r - 0.62) / 0.38, 0, 1) ** 2.6
    inside = np.clip((1 - r) * n * 0.5, 0, 1)
    light = np.exp(-(((x + 0.42) * 0.8 + (y + 0.50) * 0.6) / 0.20) ** 2 - ((-(x + 0.42) * 0.6 + (y + 0.50) * 0.8) / 0.085) ** 2) + 0.6 * np.exp(-((x - 0.50) ** 2 + (y - 0.48) ** 2) / 0.006)
    t = np.clip(0.5 + 0.5 * np.sin(np.arctan2(y, x) * 2 + 0.6), 0, 1)[..., None]
    c = np.array([150, 214, 255]) * t + np.array([255, 170, 226]) * (1 - t)
    a = np.clip(0.10 + 0.80 * rim + light, 0, 1) * inside
    c = c + (255 - c) * np.clip(light + 0.25 + 0.4 * np.clip((r - 0.93) / 0.06, 0, 1), 0, 1)[..., None]
    q = np.dstack([c * a[..., None], a * 255]).reshape(n, 2, n, 2, 4).mean((1, 3))
    q[..., :3] /= np.maximum(q[..., 3:] / 255, 1e-3)
    return Image.fromarray(q.clip(0, 255).astype(np.uint8), "RGBA")


def star(n=120):
    """A spark with four points."""
    def f(r, x, y):
        a = np.maximum(np.exp(-np.abs(x) * 26) * np.clip(1 - np.abs(y), 0, 1) ** 1.6, np.exp(-np.abs(y) * 26) * np.clip(1 - np.abs(x), 0, 1) ** 1.6)
        return a + np.exp(-(r / 0.16) ** 2)
    return soft(n, f)


def bell(on, w=118, h=132):
    """A golden bell, as the kids wear: one for every kid one kept. Not won: its shape in ink."""
    i = vh.Ink(w, h)
    cx = w / 2
    P = [(cx + s * x, y) for s, side in ((-1, [(9, 28), (23, 36), (31, 56), (35, 80), (46, 97)]), (1, [(46, 97), (35, 80), (31, 56), (23, 36), (9, 28)])) for x, y in side]
    face, dark, light = (GOLD, DEEP, (255, 240, 160)) if on else ((92, 78, 128), (70, 56, 108), (104, 90, 142))
    i.dot(cx, 24, 11, dark)
    i.dot(cx, 105, 12, dark)
    i.shape(P, face)
    i.line([(cx - 45, 98), (cx + 45, 98)], 13, dark)
    i.line([(cx - 17, 48), (cx - 21, 76)], 8, light)
    return i.done(edge=6, cut=True)


def moon(w=124, h=104):
    i = vh.Ink(w, h)
    P = [(50 + 38 * math.cos(math.radians(a)), 52 + 38 * math.sin(math.radians(a))) for a in range(40, 321, 5)]
    Q = [(68 + 32 * math.cos(math.radians(a)), 52 + 32 * math.sin(math.radians(a))) for a in range(290, 69, -5)]
    i.shape(P + Q, (255, 236, 160))
    return i.done(edge=6, cut=True)


def lock(w=84, h=100):
    i = vh.Ink(w, h)
    i.line([(26, 50), (26, 36)] + [(42 + 16 * math.cos(math.radians(a)), 34 + 16 * math.sin(math.radians(a))) for a in range(180, 361, 15)] + [(58, 50)], 9, (214, 206, 232))
    i.box(14, 46, 70, 86, 10, CREAM)
    i.dot(42, 63, 6, INK)
    i.line([(42, 63), (42, 74)], 5, INK)
    return i.done(edge=6, cut=True)


def chevron(way, w=78, h=112):
    i = vh.Ink(w, h)
    s = 1 if way > 0 else -1
    i.line([(w / 2 - 12 * s, 24), (w / 2 + 14 * s, h / 2), (w / 2 - 12 * s, h - 24)], 19, CREAM)
    return i.done(edge=6, cut=True)


def figures():
    p = vh.person
    out = {}

    def make(name, draw, w=vh.FW, h=vh.FH):
        ink = vh.Ink(w, h, vh.OVER)
        draw(ink)
        out[name] = ink.done(edge=6)
    clock = lambda i, x, y, c=GOLD: i.shape(five(x, y, 21), c)
    down = [(-14, 4), (14, 4)]
    make("Stand", lambda i: p(i, 85, 180, 140, 66, [(-33, 58), (33, 58)], down, c=CREAM))
    make("Raise", lambda i: (p(i, 74, 180, 140, 66, [(-33, 58), (40, 150)], down, elbows=[(-28, 84), (38, 108)], c=CREAM), clock(i, 120, 14)))
    make("Raise2", lambda i: (p(i, 74, 180, 140, 66, [(-33, 58), (52, 116)], down, elbows=[(-28, 84), (34, 84)], c=CREAM), clock(i, 134, 52)))
    make("Both", lambda i: p(i, 85, 180, 140, 66, [(-42, 176), (42, 176)], down, elbows=[(-38, 124), (38, 124)], c=CREAM))
    make("One", lambda i: p(i, 85, 180, 140, 66, [(-33, 58), (33, 58)], down, c=CREAM))

    def two(i):
        for x, c in ((50, CREAM), (120, (255, 206, 222))):
            p(i, x, 180, 140, 66, [(-27, 60), (27, 60)], [(-12, 4), (12, 4)], c=c, k=0.96)
    make("Two", two)
    more = vh.figures()                      # (what every game shows alike: come here, a step back, to a side, the remote)
    out.update({n: more[n] for n in ("Come", "Back", "Telly", "Step", "Enter", "Ok")})
    out.update(Bead=vh.bead(False), BeadOn=vh.bead(True))
    return out


def name(height=420):
    """The game's name: rounded letters from pink to violet, each a sticker with an ink edge; the dot of its "!" a golden star."""
    logo.LETTERS["Z"] = ([[(0.03, 0.07), (0.62, 0.07), (0.03, 0.95), (0.64, 0.95)]], 0.66)
    logo.SUN, logo.ORANGE = "#FF9AD6", "#8A5BF0"
    logo.INK = hexc("#2D1E4E")

    def dot(p, cx, cy, r):
        cy += r * 0.10
        p.shape(five(cx, cy, r * 1.72, 0.58), color=hexc("#2D1E4E"), outline=0.0)
        p.shape(five(cx, cy, r * 1.22, 0.55), color=hexc("#FFD042"), outline=0.0)
        p.shape(five(cx, cy - r * 0.05, r * 0.62, 0.55), color=hexc("#FFF0B0"), outline=0.0)
    logo.egg = dot
    logo.hexc = lambda h: hexc("#5B2FB4" if h == "#C2501E" else h)              # (the letters' side: Vrapo!'s is a dark orange)
    return vh.trim(logo.draw("Zana!", height))


def main():
    sp = figures()
    sp.update(Petal=petal(), Spark=spark(), Puff=puff(), Bubble=bubble(), Star=star(), Bell=bell(True), BellNot=bell(False), Moon=moon(), Lock=lock(), Before=chevron(-1), Next=chevron(1), Name=name())
    sp["Glow"] = soft(160, lambda r, x, y: np.clip(1 - r, 0, 1) ** 2.2)
    sp["Dot"] = soft(64, lambda r, x, y: np.clip((0.86 - r) * 32 * 0.5 + 0.5, 0, 1))
    sp["Shade"] = soft(128, lambda r, x, y: np.clip(1 - r, 0, 1) ** 1.25)
    sp["Halo"] = soft(256, lambda r, x, y: np.exp(-((r - 0.80) / 0.055) ** 2) + 0.35 * np.exp(-((r - 0.74) / 0.13) ** 2) * (r < 1))
    sp["Band"] = soft(64, lambda r, x, y: np.clip(1 - np.abs(x), 0, 1) ** 1.1 * (1.0))
    sp["Core"] = soft(64, lambda r, x, y: np.clip((0.90 - np.abs(x)) * 32 * 0.5, 0, 1))
    sp["White"] = Image.new("RGBA", (24, 24), (255, 255, 255, 255))
    for c in "0123456789":
        sp["Digit" + c] = vh.call(c, 132, face=CREAM, edge=INK, rim=9, depth=6)
    for i in range(6):
        sp[f"Wand{i}"] = Image.open(os.path.join(HERE, "out", f"wand{i}.png")).convert("RGBA")
    sheet, at, rows, y, gap = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}, [], 4, 10
    for n, im in sorted(sp.items(), key=lambda kv: (-kv[1].height, -kv[1].width)):
        row = next((r for r in rows if r[2] + im.width <= W and im.height <= r[1]), None)
        if row is None:
            row = [y, im.height, 4]
            rows.append(row)
            y += im.height + gap
            if y > H:
                raise SystemExit(f"the sheet is full at {n}")
        sheet.paste(im, (row[2], row[0]))
        at[n] = (row[2], row[0], im.width, im.height)
        row[2] += im.width + gap
    print("used", y, "of", H)
    vh.bleed(sheet).save(os.path.join(GAME, "Art", "zana_ui.png"))
    lines = ["// Written by tools/zana/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Fairy", "{",
             "    /// <summary>A picture on Zana!'s sheet (zana_ui.png): its place there and its size on a 1080 screen.</summary>",
             "    public readonly struct Pic", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;", "        public Pic(int x, int y, int w, int h)", "        {",
             f"            Uv = new Rect((x + 0.5f) / {W}f, 1f - (y + h - 0.5f) / {H}f, (w - 1f) / {W}f, (h - 1f) / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "", "    public static class ZanaSheet", "    {"]
    for n in sorted(at):
        lines.append("        public static readonly Pic {} = new Pic({}, {}, {}, {});".format(n, *at[n]))
    lines.append("        public static readonly Pic[] Digits = { " + ", ".join(f"Digit{i}" for i in range(10)) + " };")
    lines.append("        public static readonly Pic[] Wands = { " + ", ".join(f"Wand{i}" for i in range(6)) + " };")
    lines.append("        /// <summary>How far down a wand's picture its star's middle is.</summary>")
    lines.append("        public const float WandHeart = 0.25f;")
    lines.append("        /// <summary>The signs' colours, by <see cref=\"Sign\"/>.</summary>")
    lines.append("        public static readonly Color32[] Colours = { " + ", ".join("new Color32({}, {}, {}, 255)".format(*rgb(c[0])) for c in SIGNS.values()) + " };")
    lines += ["    }", "}", ""]
    open(os.path.join(GAME, "Scripts", "ZanaSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    if "--preview" in sys.argv:
        b = Image.new("RGBA", (W, y), (86, 150, 74, 255))
        b.alpha_composite(sheet.crop((0, 0, W, y)))
        b.convert("RGB").save(os.path.join(HERE, "out", "sheet.png"))


if __name__ == "__main__":
    main()
