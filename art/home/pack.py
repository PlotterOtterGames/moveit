"""The home screen's pictures made ready for the game (2026-12-25): art/home/out (home.py) -> Assets/Shell/Art, Assets/Shell/Resources/Home and Scripts/HomePictures.cs.
    motion-service-py/.venv/Scripts/python art/home/pack.py [--preview]
- home_world_<game>.png: the nine worlds, 1920 x 1080
- home_cards.png: the pictures in the nine cards, with room round them to shift
- home_stills.png: the nine figures as the cards beside the chosen one show them (the loops' first pictures, smaller)
- Resources/Home/loop_<game>.png: the chosen figure's loop, every picture cut to what's on it; loaded when its card is chosen
Colours are weighed by how much they show (in light, not in numbers), so the graphics chip can blend them as they are."""
import glob
import os
import sys
from concurrent.futures import ProcessPoolExecutor

import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
SHELL = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Shell")
OUT, ART, RES = os.path.join(HERE, "out"), os.path.join(SHELL, "Art"), os.path.join(SHELL, "Resources", "Home")
GAMES = "vrapo vishu pikturo dueli volejboll lunapark iks boks tenis".split()
SHEET = (1400, 1700)                       # home.py's drawing sheet
CARD = (250, 350, 1150, 1550)              # the card on it
ROOM = 72                                  # what a card's picture has round it to shift about in
STILL = 0.36                               # the stills' size, of the sheet


def light(a):
    a = a / 255.0
    return np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)


def numbers(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055) * 255.0


def weighed(path, size=None):
    """A picture as light times how much it shows."""
    a = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)
    al = a[..., 3:] / 255
    out = np.concatenate([light(a[..., :3]) * al, al], -1).astype(np.float32)
    if size and size != (out.shape[1], out.shape[0]):
        out = cv2.resize(out, size, interpolation=cv2.INTER_AREA if size[0] < out.shape[1] else cv2.INTER_CUBIC)
    return np.clip(out, 0, 1)


def window(w, h, soft=0.006):
    """The card's place on a sheet w x h, its corners round and its edge soft: a figure's shadow stays inside."""
    k = w / SHEET[0]
    x0, y0, x1, y1 = (v * k for v in CARD)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32) + 0.5
    r = 62 * k
    dx, dy = np.abs(x - (x0 + x1) / 2) - (x1 - x0) / 2 + r, np.abs(y - (y0 + y1) / 2) - (y1 - y0) / 2 + r
    d = np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - r
    return np.clip(-d / (soft * w), 0, 1)


def frames(game):
    """Every picture of the loop with its shadow under it."""
    out = []
    for f in sorted(glob.glob(os.path.join(OUT, "loops", game + "_??.png"))):
        a = weighed(f)
        h, w = a.shape[:2]
        s = f[:-4] + "s.png"
        if os.path.exists(s):
            q = weighed(s, (w, h)) * window(w, h)[..., None]
            a = a + q * (1 - a[..., 3:])
        out.append(a)
    return out


def tight(a, least=3 / 255):
    m = a[..., 3] > least
    y, x = np.where(m.any(1))[0], np.where(m.any(0))[0]
    return x[0], y[0], x[-1] + 1, y[-1] + 1


def write(a, path):
    im = np.concatenate([numbers(a[..., :3]), a[..., 3:] * 255], -1).round().clip(0, 255).astype(np.uint8)
    Image.fromarray(im, "RGBA").save(path)


def loop(game):
    fs = frames(game)
    h, w = fs[0].shape[:2]
    boxes = [tight(a) for a in fs]
    gap = 6
    best = None
    for wide in (1024, 1536, 2048, 2560, 3072, 4096):      # the smallest sheet that holds them all
        x = y = gap
        row, at = 0, []
        for i in sorted(range(len(fs)), key=lambda i: -(boxes[i][3] - boxes[i][1])):
            b = boxes[i]
            bw, bh = b[2] - b[0], b[3] - b[1]
            if x + bw + gap > wide:
                x, y, row = gap, y + row + gap, 0
            at.append((i, x, y))
            x, row = x + bw + gap, max(row, bh)
        high = (y + row + gap + 11) // 12 * 12
        if high <= 4096 and (best is None or wide * high < best[0] * best[1]):
            best = (wide // 12 * 12 if wide % 12 == 0 else wide, high, at)
    W, H, at = best
    sheet = np.zeros((H, W, 4), np.float32)
    cells = [None] * len(fs)
    for i, x, y in at:
        b = boxes[i]
        sheet[y:y + b[3] - b[1], x:x + b[2] - b[0]] = fs[i][b[1]:b[3], b[0]:b[2]]
        cells[i] = (x, y, b[2] - b[0], b[3] - b[1], b[0] * SHEET[0] / w, b[1] * SHEET[1] / h)
    write(sheet, os.path.join(RES, f"loop_{game}.png"))
    a = cv2.resize(fs[0], (int(SHEET[0] * STILL), int(SHEET[1] * STILL)), interpolation=cv2.INTER_AREA)
    return game, W, H, cells, a, SHEET[0] / w


# where the logo and the signs stand the picture is quiet: a corner goes softly over into one colour of its own (corner, colour, how much, how wide, how high)
QUIET = {"vrapo": [(0, "#F6DDBB", 0.80, 600, 230), (1920, "#F6DDBB", 0.80, 700, 230)], "boks": [(0, "#1D1450", 0.90, 620, 250), (1920, "#1D1450", 0.55, 640, 220)]}


def world(game):
    a = np.asarray(Image.open(os.path.join(OUT, f"{game}_world.png")).convert("RGB")).astype(np.float32)
    y, x = np.mgrid[0:a.shape[0], 0:a.shape[1]].astype(np.float32)
    for corner, colour, much, wide, high in QUIET.get(game, ()):
        d = np.sqrt((np.maximum(0, np.abs(x - corner) - wide * 0.45) / (wide * 0.55)) ** 2 + (np.maximum(0, y - high * 0.45) / (high * 0.55)) ** 2)
        k = np.clip(1 - d, 0, 1)
        k = (k * k * (3 - 2 * k) * much)[..., None]
        a = a * (1 - k) + np.array([int(colour[i:i + 2], 16) for i in (1, 3, 5)], np.float32) * k
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(ART, f"home_world_{game}.png"))
    a = Image.open(os.path.join(OUT, f"{game}_card.png")).convert("RGB")
    k = a.width / SHEET[0]
    b = [(CARD[0] - ROOM) * k, (CARD[1] - ROOM) * k, (CARD[2] + ROOM) * k, (CARD[3] + ROOM) * k]
    return game, a.crop([round(v) for v in b]).resize((560, 720), Image.LANCZOS)


def main():
    for d in (ART, RES):
        os.makedirs(d, exist_ok=True)
    with ProcessPoolExecutor(5) as pool:
        loops, cards = list(pool.map(loop, GAMES)), list(pool.map(world, GAMES))
    atlas = Image.new("RGB", (560 * 5, 720 * 2))
    for i, (g, im) in enumerate(cards):
        atlas.paste(im, (i % 5 * 560, i // 5 * 720))
    atlas.save(os.path.join(ART, "home_cards.png"))
    # the stills
    W, x, y, row, put = 2048, 8, 8, 0, {}
    boxes = {g: tight(a) for g, _, _, _, a, _ in loops}
    for g in sorted(GAMES, key=lambda g: -(boxes[g][3] - boxes[g][1])):
        b = boxes[g]
        if x + b[2] - b[0] + 8 > W:
            x, y, row = 8, y + row + 8, 0
        put[g] = (x, y)
        x, row = x + b[2] - b[0] + 8, max(row, b[3] - b[1])
    H = next(h for h in (512, 768, 1024, 1536, 2048) if h >= y + row + 8)
    sheet = np.zeros((H, W, 4), np.float32)
    f = lambda v: ("%.5f" % v).rstrip("0").rstrip(".") + "f"
    rect = lambda *v: "new Rect(" + ", ".join(f(q) for q in v) + ")"
    # on the card: (0, 0) its left lower corner, (1, 1) its right upper one
    cw, ch = CARD[2] - CARD[0], CARD[3] - CARD[1]
    place = lambda x0, y0, w, h: ((x0 - CARD[0]) / cw, (CARD[3] - y0 - h) / ch, w / cw, h / ch)
    L = ["using UnityEngine;", "", "// Written by art/home/pack.py: don't change it here.", "namespace MoveIt.Shell", "{",
         "    /// <summary>Where the home screen's pictures lie: a card's picture and still on their sheets, a figure's place on its card (0, 0 = the card's left lower corner, 1, 1 its right upper one), every picture of its loop.</summary>",
         "    public static class HomePictures", "    {",
         f"        /// <summary>A card's picture has this much more round it, in parts of the card, to shift about in.</summary>",
         f"        public static readonly Vector2 Room = new Vector2({f(ROOM / cw)}, {f(ROOM / ch)});", "",
         "        public readonly struct Figure", "        {", "            public readonly string Game;", "            public readonly Rect Card, Still, StillAt;", "            public readonly Rect[] Frames, At;",
         "            public Figure(string game, Rect card, Rect still, Rect stillAt, Rect[] frames, Rect[] at) { Game = game; Card = card; Still = still; StillAt = stillAt; Frames = frames; At = at; }", "        }", "",
         "        public static readonly Figure[] All =", "        {"]
    total = 0
    for i, (g, lw, lh, cells, a, k) in enumerate(loops):
        b, (x, y) = boxes[g], put[g]
        bw, bh = b[2] - b[0], b[3] - b[1]
        sheet[y:y + bh, x:x + bw] = a[b[1]:b[3], b[0]:b[2]]
        total += lw * lh
        L.append(f'            new Figure("{g}", {rect(i % 5 / 5, 1 - (i // 5 + 1) / 2, 1 / 5, 1 / 2)}, {rect(x / W, 1 - (y + bh) / H, bw / W, bh / H)},')
        L.append(f"                {rect(*place(b[0] / STILL, b[1] / STILL, bw / STILL, bh / STILL))},")
        L.append("                new[] { " + ", ".join(rect(c[0] / lw, 1 - (c[1] + c[3]) / lh, c[2] / lw, c[3] / lh) for c in cells) + " },")
        L.append("                new[] { " + ", ".join(rect(*place(c[4], c[5], c[2] * k, c[3] * k)) for c in cells) + " }),")
        print(f"{g:10} loop {lw} x {lh}, {len(cells)} pictures")
    write(sheet, os.path.join(ART, "home_stills.png"))
    L += ["        };", "    }", "}", ""]
    open(os.path.join(SHELL, "Scripts", "HomePictures.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(L))
    print("loops", round(total / 1e6, 1), "M pixels =", round(total * 3.56 / 8 / 1e6, 1), "MB as ASTC 6x6; stills", W, H)


if __name__ == "__main__":
    main()
