"""Iks!'s screen as one small sheet (2026-12-25): nothing on it is written. The small white person every new game of ours has (tools/vrapo/hud.py) shows what is needed to begin, a
number how many photos one has, drops of paint how much is on one, a star a golden photo.
motion-service-py/.venv/Scripts/python tools/iks/hud.py [--preview]   ->   Assets/Games/Iks/Art/iks_ui.png and Scripts/IksSheet.cs"""
import importlib.util
import math
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
spec = importlib.util.spec_from_file_location("vrapo_hud", os.path.join(REPO, "tools", "vrapo", "hud.py"))
vh = importlib.util.module_from_spec(spec)
spec.loader.exec_module(vh)
GAME = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Iks")
W, H = 1024, 1024
CREAM, RED, GREEN, GOLD, NIGHT = (255, 250, 238), (240, 58, 48), (52, 178, 82), (255, 201, 60), vh.NIGHT


def soft(n, f, colour=(255, 255, 255)):
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    x, y = (x + 0.5) / n * 2 - 1, (y + 0.5) / n * 2 - 1
    a = np.clip(f(np.hypot(x, y), x, y), 0, 1)
    return Image.fromarray(np.dstack([np.full((n, n), c, np.float32) for c in colour] + [a * 255]).astype(np.uint8), "RGBA")


def star(n=92, colour=GOLD):
    i = vh.Ink(n, n)
    c = n / 2
    pts = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        r = c * (0.80 if k % 2 == 0 else 0.42)
        pts.append((c + math.cos(a) * r, c + 2 + math.sin(a) * r))
    i.shape(pts, colour)
    for k in range(0, 10, 2):
        i.dot(pts[k][0] + (c - pts[k][0]) * 0.07, pts[k][1] + (c - pts[k][1]) * 0.07, 3.4, colour)
    return i.done(cut=True)


def crown(w=132, h=100):
    i = vh.Ink(w, h)
    i.shape([(18, 78), (12, 30), (40, 52), (66, 16), (92, 52), (120, 30), (114, 78)], GOLD)
    i.box(18, 74, 114, 88, 6, GOLD)
    for x, y in ((12, 28), (66, 14), (120, 28)):
        i.dot(x, y, 7, CREAM)
    i.dot(66, 66, 6, RED)
    return i.done(cut=True)


def figures():
    p = vh.person
    out = {}

    def make(name, draw):
        ink = vh.Ink(vh.FW, vh.FH, vh.OVER)
        draw(ink)
        out[name] = ink.done(edge=6)
    down = [(-14, 4), (14, 4)]
    make("Stand", lambda i: p(i, 85, 180, 140, 66, [(-33, 58), (33, 58)], down, c=CREAM))
    make("Both", lambda i: p(i, 85, 180, 140, 66, [(-42, 176), (42, 176)], down, elbows=[(-38, 124), (38, 124)], c=CREAM))

    def two(i):
        for x in (50, 120):
            p(i, x, 180, 140, 66, [(-27, 60), (27, 60)], [(-12, 4), (12, 4)], c=CREAM, k=0.96)
    make("Two", two)
    more = vh.figures()
    out.update({n: more[n] for n in ("Come", "Back", "Telly", "Step", "Enter", "Ok")})
    out.update(Bead=vh.bead(False), BeadOn=vh.bead(True))
    return out


def main():
    sp = figures()
    sp.update(Star=star(), Crown=crown())
    sp["Glow"] = soft(128, lambda r, x, y: np.clip(1 - r, 0, 1) ** 2.0)
    sp["Shade"] = soft(128, lambda r, x, y: np.clip(1 - np.maximum(np.maximum(np.abs(x), np.abs(y)), r * 0.78) ** 1.0, 0, 1) ** 0.8 * 1.0)
    sp["Floor"] = soft(96, lambda r, x, y: np.clip(1 - r, 0, 1) ** 1.3)
    sp["Bit"] = Image.new("RGBA", (20, 12), (255, 255, 255, 255))
    sp["White"] = Image.new("RGBA", (24, 24), (255, 255, 255, 255))
    for c in "0123456789":
        sp["Digit" + c] = vh.trim(vh.call(c, 118, face=CREAM, edge=NIGHT, rim=9, depth=5))
    sheet, at, rows, y, gap = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}, [], 4, 8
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
    os.makedirs(os.path.join(GAME, "Art"), exist_ok=True)
    vh.bleed(sheet).save(os.path.join(GAME, "Art", "iks_ui.png"))
    lines = ["// Written by tools/iks/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Iks", "{",
             "    /// <summary>A picture on Iks!'s sheet (iks_ui.png): its place there and its size on a 1080 screen.</summary>",
             "    public readonly struct Pic", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;", "        public Pic(int x, int y, int w, int h)", "        {",
             f"            Uv = new Rect((x + 0.5f) / {W}f, 1f - (y + h - 0.5f) / {H}f, (w - 1f) / {W}f, (h - 1f) / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "", "    public static class IksSheet", "    {"]
    for n in sorted(at):
        lines.append("        public static readonly Pic {} = new Pic({}, {}, {}, {});".format(n, *at[n]))
    lines.append("        public static readonly Pic[] Digits = { " + ", ".join(f"Digit{i}" for i in range(10)) + " };")
    lines += ["    }", "}", ""]
    open(os.path.join(GAME, "Scripts", "IksSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    if "--preview" in sys.argv:
        os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
        b = Image.new("RGBA", (W, y), (124, 196, 184, 255))
        b.alpha_composite(sheet.crop((0, 0, W, y)))
        b.convert("RGB").save(os.path.join(HERE, "out", "sheet.png"))


if __name__ == "__main__":
    main()
