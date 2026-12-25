"""Yjet!'s screen as one sheet (2026-12-24), after Vrapo!'s (tools/vrapo/hud.py: its small white person, its ink edge). What to do is shown: the person
runs, or holds out the arms. The only word is the game's name.

    motion-service-py/.venv/Scripts/python tools/space/hud.py [--preview]   ->  Art/yjet_ui.png, Art/yjet_fx.png, Scripts/SpaceSheet.cs"""
import importlib.util
import math
import os
import sys
from concurrent.futures import ProcessPoolExecutor

import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("vrapo_hud", os.path.join(HERE, "..", "vrapo", "hud.py"))
vh = importlib.util.module_from_spec(spec)
spec.loader.exec_module(vh)
sys.path.insert(0, HERE)
import lettering  # noqa: E402
Ink, person, arrow, trim, bleed = vh.Ink, vh.person, vh.arrow, vh.trim, vh.bleed
NIGHT, SUN, CORAL, WHITE, CREAM, SKY = vh.NIGHT, vh.SUN, vh.CORAL, vh.WHITE, vh.CREAM, vh.SKY
GAME = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Space")
W, H = 2048, 1024


def wings(lift=0):
    """The person with its arms out; or both lower (degrees)."""
    i = Ink(300, 226, 26)
    hands = []
    for s in (-1, 1):
        a = math.radians(lift)
        hands.append((s * (13 + 88 * math.cos(a)), 104 + 88 * math.sin(a)))
    person(i, 150, 180, 140, 66, hands, [(-14, 4), (14, 4)])
    return i.done()


def star(size):
    i = Ink(size, size)
    c, r = size / 2, size * 0.36
    pts = []
    for k in range(60):
        a = 2 * math.pi * k / 60 - math.pi / 2
        q = abs((k % 12) - 6) / 6
        rr = r * (0.55 + 0.45 * q ** 1.1)
        pts.append((c + math.cos(a) * rr, c + 1 + math.sin(a) * rr))
    i.shape(pts, SUN)
    return i.done(edge=max(3, size // 14), cut=True)


def run():
    """The person running on the spot: one knee up, the other side's fist (the game mirrors it for the next step)."""
    i = Ink(170, 226, 26)
    person(i, 85, 180, 142, 68, [(-40, 98), (34, 66)], [(-13, 4), (19, 38)], knees=[(-11, 36), (27, 74)], elbows=[(-38, 70), (42, 88)])
    return i.done()


def ball(full):
    """A small planet: white, for the game to colour; one he hasn't been to: only where it is."""
    i = Ink(62, 62)
    if full:
        i.dot(31, 31, 20, WHITE)
        return i.done(edge=6, cut=True)
    i.dot(31, 31, 13, (122, 136, 196))
    return i.done(edge=6, cut=True)


def chevron():
    i = Ink(80, 110)
    i.line([(56, 22), (24, 55), (56, 88)], 17, WHITE)
    return i.done(cut=True)


def fx():
    """The air's bits, white on clear, 256 each: a soft light, a sparkle, a puff, a ring; nothing, a streak across, a star, a full square (the second one is empty too)."""
    n = 256
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    u, v = (x + 0.5) / n * 2 - 1, (y + 0.5) / n * 2 - 1
    r = np.hypot(u, v)
    soft = np.clip(1 - r / 0.97, 0, 1) ** 2.2
    a = np.arctan2(v, u)
    puff = np.zeros((n, n), np.float32)
    for k, (px, py, pr) in enumerate(((0, 0.02, 0.60), (-0.38, 0.14, 0.42), (0.40, 0.10, 0.44), (-0.16, -0.32, 0.44), (0.24, -0.28, 0.42), (0.05, 0.36, 0.42))):
        puff = np.maximum(puff, np.clip((pr - np.hypot(u - px, v - py)) / 0.13, 0, 1))
    puff = cv2.GaussianBlur(puff * puff * (3 - 2 * puff), (0, 0), 4)
    none = np.zeros((n, n), np.float32)
    ring = np.exp(-((r - 0.78) / 0.085) ** 2) * np.clip((0.99 - r) / 0.05, 0, 1)
    streak = np.exp(-(v / 0.30) ** 2) * np.clip((1 - np.abs(v)) / 0.2, 0, 1)
    k = np.abs(((a + math.pi / 2) / (2 * math.pi) * 5) % 1 - 0.5) * 2
    five = np.clip((0.86 * (0.50 + 0.50 * k ** 1.1) - r) / 0.035, 0, 1)
    full = np.ones((n, n), np.float32)
    m = np.concatenate([np.concatenate([np.clip(q, 0, 1) for q in row], 1) for row in ((soft, none, puff, ring), (none, streak, five, full))], 0)
    im = np.dstack([np.full_like(m, 255)] * 3 + [m * 255]).astype(np.uint8)
    cv2.imwrite(os.path.join(GAME, "Art", "yjet_fx.png"), im)


def word(w):
    return trim(lettering.draw(*w[1:]))


def main():
    v = vh.figures()
    sp = {n: v[n] for n in ("Stand", "Hands", "Step", "Come", "Back", "Telly", "Enter", "Ok")}
    sp.update(Run=run(), Ball=ball(True), BallOff=ball(False))
    sp.update(Bead=vh.bead(False), BeadOn=vh.bead(True), Level=wings(), Low=wings(lift=-34), StarBig=star(150), Chevron=chevron())
    words = [("LogoSq", "Yjet!", 380, lettering.SUNNY, 1.0), ("LogoEn", "Stars!", 380, lettering.SUNNY, 1.0)]
    with ProcessPoolExecutor(2) as ex:
        sp.update(zip([w[0] for w in words], ex.map(word, words)))
    sp["White"] = Image.new("RGBA", (24, 24), (255, 255, 255, 255))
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
    bleed(sheet).save(os.path.join(GAME, "Art", "yjet_ui.png"))
    fx()
    q = ["// Written by tools/space/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Space", "{",
         "    /// <summary>A picture on Yjet!'s sheet (yjet_ui.png): its place there and its size on a 1080 screen.</summary>",
         "    public readonly struct SpacePicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;",
         "        public SpacePicture(int x, int y, int w, int h)", "        {",
         f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {H}f, w / {W}f, h / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "",
         "    public static class SpaceSheet", "    {"]
    for n in sorted(at):
        q.append("        public static readonly SpacePicture {} = new SpacePicture({}, {}, {}, {});".format(n, *at[n]))
    q.append("        public static SpacePicture Logo => CommonStrings.Albanian ? LogoSq : LogoEn;")
    q += ["    }", "}", ""]
    open(os.path.join(GAME, "Scripts", "SpaceSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(q))
    if "--preview" in sys.argv:
        b = Image.new("RGBA", (W, y), (84, 128, 190, 255))
        b.alpha_composite(sheet.crop((0, 0, W, y)))
        b.convert("RGB").resize((W * 3 // 4, y * 3 // 4)).save(os.path.join(HERE, "out", "sheet.png"))


if __name__ == "__main__":
    main()
