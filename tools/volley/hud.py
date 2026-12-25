"""Volejboll!'s screen as one sheet (2026-12-25): plain and round, flat colours, no shine. The score as two tiles, a small white person who shows the move, the
faces of who plays (art/volley/portraits), a word now and then. Letters: Inter (OFL), as it comes with Blender; every word is painted here, in Albanian and English.

python tools/volley/hud.py [--preview]  ->  Assets/Games/Volley/Art/volley_ui.png, Scripts/VolleySheet.cs
"""
import importlib.util
import math
import os
import sys
from multiprocessing import Pool

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("blade_hud", os.path.join(HERE, "..", "blade", "hud.py"))
bh = importlib.util.module_from_spec(spec)
spec.loader.exec_module(bh)
S, canvas, down, up, font, bleed, limb = bh.S, bh.canvas, bh.down, bh.up, bh.font, bh.bleed, bh.limb
GAME = os.path.join(bh.rh.REPO, "unity", "MoveItGames", "Assets", "Games", "Volley")
bh.PORTRAITS = os.path.join(bh.rh.REPO, "art", "volley", "portraits")
W, H = 2048, 2048
INK, WHITE = (36, 54, 92), (255, 255, 255)
RED, YELLOW, BLUE, CORAL, GREEN, GREY = (242, 86, 74), (255, 192, 46), (47, 127, 232), (255, 122, 66), (46, 178, 112), (152, 166, 192)
bh.NAVY = INK

NAMES = ["Drita", "Ilir", "Besa", "Arben", "Jona", "Luan", "Rina", "Altin", "Dea", "Erion", "Kejsi", "Bledi", "Ana", "Driton"]    # (VolleyLevel.Names)
FACES = ["you", "mate", "you2", "mate2"] + [n.lower() for n in NAMES]


def ball(n, turn=(0.5, 0.35, 0.2), edge=0):
    """The very ball the game throws (volley_ball.png on a round cube), seen from the front."""
    tile = np.asarray(Image.open(os.path.join(GAME, "Art", "volley_ball.png")).convert("RGB")).astype(np.float32)
    k = 4
    m = n * k
    y, x = np.mgrid[0:m, 0:m].astype(np.float32)
    x, y = (x + .5) / m * 2 - 1, 1 - (y + .5) / m * 2
    r = np.hypot(x, y)
    z = np.sqrt(np.clip(1 - r * r, 0, 1))
    p = np.stack([x, y, z], -1)
    a, b, c = turn
    rx = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
    ry = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]])
    rz = np.array([[math.cos(c), -math.sin(c), 0], [math.sin(c), math.cos(c), 0], [0, 0, 1]])
    q = p @ (rx @ ry @ rz).astype(np.float32)
    outs = np.array([(0, 0, 1), (0, 0, -1), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0)], np.float32)
    ups = np.array([(0, 1, 0), (0, 1, 0), (0, 0, 1), (0, 0, 1), (1, 0, 0), (1, 0, 0)], np.float32)
    f = np.argmax(q @ outs.T, -1)
    o, u = outs[f], ups[f]
    s = np.cross(u, o)
    d = np.sum(q * o, -1)
    i, j = np.arctan(np.sum(q * s, -1) / d) / (math.pi / 2) + .5, np.arctan(np.sum(q * u, -1) / d) / (math.pi / 2) + .5
    h, w = tile.shape[:2]
    px = ((f % 3 + np.clip(i, .01, .99)) / 3 * w).astype(int).clip(0, w - 1)
    py = ((f // 3 + 1 - np.clip(j, .01, .99)) / 2 * h).astype(int).clip(0, h - 1)
    rgb = tile[py, px]
    light = 0.80 + 0.26 * np.clip(p @ np.array([-.45, .75, .5], np.float32), 0, 1)
    rgb = np.clip(rgb * light[..., None], 0, 255)
    R = 1 - edge / n * 2
    if edge:    # (its leather a little smaller, an ink edge round it)
        small = ball(n - 2 * edge, turn)
        im, dr = canvas(n, n)
        dr.ellipse(up(0, 0, n, n), fill=INK + (255,))
        im = down(im)
        im.alpha_composite(small, (edge, edge))
        return im
    al = np.clip((R - r) * m / 2, 0, 1) * 255
    out = np.dstack([rgb, al]).astype(np.float32)
    A = out[..., 3:] / 255
    pre = np.concatenate([out[..., :3] * A, out[..., 3:]], -1).reshape(n, k, n, k, 4).mean((1, 3))
    c_ = np.where(pre[..., 3:] > .5, pre[..., :3] / np.maximum(pre[..., 3:] / 255, 1e-3), 0)
    return Image.fromarray(np.concatenate([c_, pre[..., 3:]], -1).clip(0, 255).astype(np.uint8), "RGBA")


def title():
    """The name; its last o is the ball."""
    size, rim, depth = 176, 13, 8
    whole = bh.call("Volejb ll!".replace(" ", "o"), size, WHITE, RED, rim=rim, depth=depth)
    # (where that o stands: measured off the letters)
    f = font(size * S, 900)
    apart = int(size * 0.008 * S) + int(size * S * 0.014)
    word = "Volejboll!"
    x0 = f.getbbox(word)[0]
    i = 6
    left = 14 * S - x0 + f.getlength(word[:i + 1]) - f.getlength("o") + apart * i
    box = f.getbbox("o")
    ref = f.getbbox("ËHgp")
    cx, cy = (left + (box[0] + box[2]) / 2) / S, (14 * S - ref[1] + (box[1] + box[3]) / 2) / S
    # call() trims to what's painted, less two pixels: its left edge is the V's rim
    v = f.getbbox("V")
    x_trim = (14 * S - x0 + v[0]) / S - rim - 2
    top = (14 * S - ref[1] + min(f.getbbox(c)[1] for c in word)) / S - rim - 2
    n = int((box[3] - box[1]) / S + 16)
    b = ball(n, (0.55, 0.45, 0.35), edge=5)
    whole.alpha_composite(b, (int(round(cx - max(0, x_trim) - n / 2)), int(round(cy - max(0, top) - n / 2))))
    return whole


# ---- the small person

def figure(kind, with_ball=True, w=250, h=300):
    """White, an ink edge: seen as in a mirror. low = both hands together, low; up = both up; hit = one arm swings; ready = both up, no ball."""
    im, d = canvas(w, h)
    x, y = w / 2, 110
    e = 6.5
    bend = 10 if kind == "low" else 0

    def body(c, g):
        for s in (-1, 1):
            limb(d, [(x + s * 15, y + 98), (x + s * (26 + bend), y + 134), (x + s * 24, y + 172)], c, 23 + g)
        d.rounded_rectangle(up(x - 31 - g / 2, y + 22 - g / 2 + bend * .4, x + 31 + g / 2, y + 114 + g / 2), radius=(25 + g / 2) * S, fill=c + (255,))
        d.ellipse(up(x - 29 - g / 2, y - 48 - g / 2 + bend, x + 29 + g / 2, y + 10 + g / 2 + bend), fill=c + (255,))

    def arms(c, g):
        k = 19 + g
        if kind == "low":
            for s in (-1, 1):
                limb(d, [(x + s * 28, y + 42), (x + s * 34, y + 74), (x + s * 5, y + 104)], c, k)
        elif kind in ("up", "ready"):
            for s in (-1, 1):
                limb(d, [(x + s * 27, y + 40), (x + s * 58, y + 12), (x + s * (34 if kind == "up" else 52), y - 48)], c, k)
        elif kind == "stand":
            for s in (-1, 1):
                limb(d, [(x + s * 28, y + 42), (x + s * 48, y + 78), (x + s * 46, y + 112)], c, k)
        else:
            limb(d, [(x - 28, y + 42), (x - 60, y + 62), (x - 52, y + 28)], c, k)
            limb(d, [(x + 27, y + 40), (x + 60, y + 16), (x + 70, y - 38)], c, k)
    body(INK, 2 * e)
    if kind == "low":
        body(WHITE, 0)
        arms(INK, 2 * e - 3)
        arms(WHITE, 0)
    else:
        arms(INK, 2 * e)
        body(WHITE, 0)
        arms(WHITE, 0)
    if kind == "hit":
        # the way the hand goes: an arc with a head
        pts = [(x + 70 + 2 - 74 * (1 - math.cos(t)), y - 58 - 16 * math.sin(t * 1.5)) for t in np.linspace(0.05, 1.15, 14)]
        for c, g in ((INK, 9), (CORAL, 0)):
            d.line(up(*pts), fill=c + (255,), width=int((11 + g) * S), joint="curve")
            q, p = pts[-1], pts[-3]
            m = math.dist(p, q)
            dx, dy = (q[0] - p[0]) / m, (q[1] - p[1]) / m
            r = 17 + g * .7
            d.polygon(up((q[0] - dy * r, q[1] + dx * r), (q[0] + dx * r * 1.3, q[1] + dy * r * 1.3), (q[0] + dy * r, q[1] - dx * r)), fill=c + (255,))
    im = down(im)
    if with_ball and kind != "ready":
        n = 52
        b = ball(n, edge=4)
        at = {"low": (x + 0, y + 128), "up": (x, y - 60), "hit": (x + 88, y - 60)}[kind]
        if kind == "low":
            at = (x, y + 64)        # (coming down onto the forearms)
        im.alpha_composite(b, (int(at[0] - n / 2), int(max(0, at[1] - n / 2))))
    return im


def step_in():
    """Come before the camera: the person between two arrows."""
    im = Image.new("RGBA", (420, 300), (0, 0, 0, 0))
    im.alpha_composite(figure("stand", False), (85, 0))
    big, d = canvas(420, 300)
    for s in (-1, 1):
        a = 210 + s * 150
        p = [(a + s * 34, 158), (a + s * 34, 186), (a - s * 2, 186), (a - s * 2, 210), (a - s * 44, 172), (a - s * 2, 134), (a - s * 2, 158)]
        d.line(up(*(p + p[:2])), fill=INK + (255,), width=13 * S, joint="curve")
        d.polygon(up(*p), fill=WHITE + (255,))
    im.alpha_composite(down(big))
    return im


# ---- furniture

def tile():
    """A score's place: white, for its team's colour."""
    w, h = 132, 116
    im, d = canvas(w, h)
    d.rounded_rectangle(up(2, 6, w - 2, h - 2), radius=26 * S, fill=(196, 196, 204, 255))
    d.rounded_rectangle(up(2, 2, w - 2, h - 9), radius=26 * S, fill=WHITE + (255,))
    return down(im)


def pill():
    """A label's place, white (nine pieces, corner 36)."""
    n, h = 120, 80
    im, d = canvas(n, h)
    d.rounded_rectangle(up(2, 2, n - 2, h - 2), radius=36 * S, fill=WHITE + (255,))
    return down(im)


def ring():
    """Round a face: white, for a colour."""
    n = 156
    im, d = canvas(n, n)
    d.ellipse(up(2, 2, n - 2, n - 2), fill=WHITE + (255,))
    return down(im)


def person_icon(d, x, c, k=1.0, y=0):
    d.ellipse(up(x - 15 * k, y + 6 * k, x + 15 * k, y + 37 * k), fill=c + (255,))
    d.pieslice(up(x - 25 * k, y + 41 * k, x + 25 * k, y + 107 * k), 180, 360, fill=c + (255,))


def icon(kind):
    w, h = 132, 80
    im, d = canvas(w, h)
    c = INK
    if kind == "one":
        person_icon(d, w / 2, c)
    elif kind == "together":
        for s in (-1, 1):
            person_icon(d, w / 2 + s * 25, c)
        d.line(up((w / 2, 40), (w / 2, 74)), fill=WHITE + (0,), width=3 * S)
    elif kind == "versus":
        person_icon(d, 28, RED)
        person_icon(d, w - 28, (240, 172, 20))
        d.line(up((w / 2, 12), (w / 2, 74)), fill=c + (255,), width=5 * S)
        for k in range(4):
            d.line(up((w / 2 - 9, 18 + 11 * k), (w / 2 + 9, 18 + 11 * k)), fill=c + (255,), width=3 * S)
    elif kind.startswith("level"):
        n = int(kind[-1])
        for i in range(3):
            q = 22 + 20 * i
            d.rounded_rectangle(up(22 + i * 32, 74 - q, 46 + i * 32, 74), radius=7 * S, fill=((GREEN, (244, 166, 30), RED)[n - 1] if i < n else (208, 216, 230)) + (255,))
    im = down(im)
    if kind == "ball":
        im.alpha_composite(ball(72, edge=0), (30, 4))
    if kind == "cup":
        im.alpha_composite(cup(76), (28, 2))
    return im


def cup(n):
    """The cup: two flat golds."""
    im, d = canvas(200, 200)
    a, b, dark = (255, 196, 44), (255, 222, 110), (226, 150, 20)
    for s in (-1, 1):
        d.arc(up(100 + s * 58 - 34, 34, 100 + s * 58 + 34, 98), 0, 360, fill=a + (255,), width=13 * S)
    d.rectangle(up(92, 120, 108, 158), fill=dark + (255,))
    d.pieslice(up(46, -46, 154, 138), 0, 180, fill=a + (255,))
    d.rounded_rectangle(up(42, 18, 158, 50), radius=10 * S, fill=a + (255,))
    d.pieslice(up(62, -30, 118, 118), 90, 180, fill=b + (255,))
    d.rectangle(up(62, 44, 74, 48), fill=b + (255,))
    d.rounded_rectangle(up(62, 152, 138, 184), radius=9 * S, fill=INK + (255,))
    im = down(im)
    return im if n == 200 else im.resize((n, n), Image.LANCZOS)


def bang():
    n = 96
    im, d = canvas(n, n)
    d.ellipse(up(2, 2, n - 2, n - 2), fill=WHITE + (255,))
    d.ellipse(up(8, 8, n - 8, n - 8), fill=RED + (255,))
    d.rounded_rectangle(up(n / 2 - 7, 20, n / 2 + 7, 56), radius=7 * S, fill=WHITE + (255,))
    d.ellipse(up(n / 2 - 8, 62, n / 2 + 8, 78), fill=WHITE + (255,))
    return down(im)


def tick():
    n = 62
    im, d = canvas(n, n)
    d.ellipse(up(1, 1, n - 1, n - 1), fill=WHITE + (255,))
    d.ellipse(up(6, 6, n - 6, n - 6), fill=GREEN + (255,))
    d.line(up((19, 32), (28, 41), (44, 22)), fill=WHITE + (255,), width=8 * S, joint="curve")
    return down(im)


def ok():
    n = 76
    im, d = canvas(n, n)
    d.ellipse(up(2, 2, n - 2, n - 2), fill=WHITE + (255,))
    d.text((n * S / 2, n * S / 2), "OK", font=font(29 * S, 850), fill=INK + (255,), anchor="mm")
    return down(im)


def chevron(c=INK):
    w, h = 34, 54
    im, d = canvas(w, h)
    p = [(9, 9), (25, h / 2), (9, h - 9)]
    limb(d, p, c, 11)
    return down(im)


WORDS = {   # name: (Albanian, English, how it's painted)
    "Out": ("Jashtë!", "Out!", "call"), "Net": ("Rrjetë!", "Net!", "call"), "Block": ("Bllok!", "Block!", "good"),
    "Won": ("Fitove!", "You win!", "won"), "WonTwo": ("Fituat!", "You win!", "won"), "Lost": ("Humbe", "You lose", "lost"), "LostTwo": ("Humbët", "You lose", "lost"),
    "WinsRed": ("Fitoi e kuqja!", "Red wins!", "won"), "WinsYellow": ("Fitoi e verdha!", "Yellow wins!", "wonyellow"),
    "Champion": ("Kampion!", "Champion!", "won"), "ChampionTwo": ("Kampionë!", "Champions!", "won"),
    "Round1": ("Çerekfinalja", "Quarter-final", "round"), "Round2": ("Gjysmëfinalja", "Semi-final", "round"), "Round3": ("Finalja", "Final", "round"),
    "One": ("1 lojtar", "1 player", "label"), "Versus": ("Kundër", "Versus", "label"), "Together": ("Bashkë", "Together", "label"),
    "Match": ("Ndeshje", "Match", "label"), "Cup": ("Turne", "Tournament", "label"), "Easy": ("Lehtë", "Easy", "label"), "Medium": ("Mesatare", "Medium", "label"), "Hard": ("Vështirë", "Hard", "label"),
}


def paint(word, kind):
    if kind == "call":
        return bh.call(word, 118, WHITE, CORAL, rim=9)
    if kind == "good":
        return bh.call(word, 118, WHITE, GREEN, rim=9)
    if kind == "won":
        return bh.call(word, 138, WHITE, RED, rim=11, depth=6)
    if kind == "wonyellow":
        return bh.call(word, 138, WHITE, (240, 166, 16), rim=11, depth=6)
    if kind == "lost":
        return bh.call(word, 128, WHITE, (118, 134, 168), rim=10, depth=6)
    if kind == "round":
        return bh.text(word, 58, 850, INK)
    return bh.text(word, 40, 750, INK)


def sprites():
    out = {"White": Image.new("RGBA", (24, 24), (255, 255, 255, 255)), "Soft": bh.soft()}
    out["Panel"], out["Tile"], out["Pill"], out["Ring"] = bh.panel(r=30), tile(), pill(), ring()
    out["Low"], out["Up"], out["Swing"], out["Ready"], out["StepIn"] = figure("low"), figure("up"), figure("hit"), figure("ready"), step_in()
    out["Stand"] = figure("stand", False)
    out["Ball"], out["BigCup"], out["Bang"], out["Tick"], out["Ok"], out["Chevron"] = ball(60, edge=4), cup(200), bang(), tick(), ok(), chevron()
    for k in ("one", "versus", "together", "ball", "cup", "level1", "level2", "level3"):
        out["Icon" + k.capitalize()] = icon(k)
    for c in "0123456789":
        out["Digit" + c] = bh.text(c, 84, 850, WHITE)
    out["Vs"] = bh.call("vs", 104, WHITE, INK, rim=9)
    out["Title"] = title()
    for f in FACES:
        out["Face" + f.capitalize()] = bh.portrait(f, 138)
    for i in range(0, len(NAMES), 2):
        out["Pair" + NAMES[i]] = bh.text(f"{NAMES[i]} · {NAMES[i + 1]}", 44, 800, WHITE)
    jobs = [(w, kind) for sq, en, kind in WORDS.values() for w in (sq, en)]
    with Pool(6) as pool:
        done = pool.starmap(paint, jobs, chunksize=4)
    for i, key in enumerate(WORDS):
        out[key + "Sq"], out[key + "En"] = done[2 * i], done[2 * i + 1]
    return out


def main():
    sp = sprites()
    sheet, at = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}
    gap, y, rows = 6, 0, []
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
    bleed(sheet).save(os.path.join(GAME, "Art", "volley_ui.png"))
    pic = lambda n: "new VolleyPicture({}, {}, {}, {})".format(*at[n])
    L = ["// Written by tools/volley/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Volley", "{",
         "    /// <summary>A picture on Volejboll!'s sheet (volley_ui.png): its place there and its size on a 1080 screen.</summary>",
         "    public readonly struct VolleyPicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;",
         "        public VolleyPicture(int x, int y, int w, int h)", "        {",
         f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {H}f, w / {W}f, h / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "",
         "    /// <summary>A word in both languages.</summary>", "    public readonly struct VolleyWord", "    {", "        readonly VolleyPicture _sq, _en;",
         "        public VolleyWord(VolleyPicture sq, VolleyPicture en) { _sq = sq; _en = en; }", "        public VolleyPicture Now => CommonStrings.Albanian ? _sq : _en;", "    }", "",
         "    public static class VolleySheet", "    {"]
    words = set()
    for key in WORDS:
        words |= {key + "Sq", key + "En"}
        L.append(f"        public static readonly VolleyWord Word{key} = new VolleyWord({pic(key + 'Sq')}, {pic(key + 'En')});")
    for n in sorted(at):
        if n not in words:
            L.append(f"        public static readonly VolleyPicture {n} = {pic(n)};")
    L.append("        public static readonly VolleyPicture[] Digits = { " + ", ".join(f"Digit{i}" for i in range(10)) + " };")
    L.append("        /// <summary>The computer's fourteen, as VolleyLevel.Names; the seven pairs.</summary>")
    L.append("        public static readonly VolleyPicture[] Faces = { " + ", ".join("Face" + n for n in NAMES) + " };")
    L.append("        public static readonly VolleyPicture[] Pairs = { " + ", ".join("Pair" + NAMES[i] for i in range(0, 14, 2)) + " };")
    L.append("        public static readonly VolleyWord[] Rounds = { WordRound1, WordRound2, WordRound3 };")
    L += ["    }", "}", ""]
    open(os.path.join(GAME, "Scripts", "VolleySheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(L))
    if "--preview" in sys.argv:
        os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
        back = Image.new("RGBA", (W, y), (222, 196, 150, 255))
        back.alpha_composite(sheet.crop((0, 0, W, y)))
        back.convert("RGB").save(os.path.join(HERE, "out", "sheet.png"))


if __name__ == "__main__":
    main()
