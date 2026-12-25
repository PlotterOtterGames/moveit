"""Boks!'s screen as one sheet (2026-12-25): plain and round, flat colours. Two faces with their health above, the clock between them, a small white person
with red gloves who shows a move, a word now and then. The faces: art/boks/run.sh portraits. Letters: Inter (OFL), as it comes with Blender; every word is
painted here, in Albanian and English.

python tools/boks/hud.py [--preview] [--mock <a picture of a bout> <out> [their name]]  ->  Assets/Games/Ring/Art/boks_ui.png, Scripts/RingSheet.cs
"""
import importlib.util
import math
import os
import sys
from multiprocessing import Pool

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))


def load(name, *path):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, "..", *path))
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


bh = load("blade_hud", "blade", "hud.py")
S, canvas, down, up, font, bleed, limb = bh.S, bh.canvas, bh.down, bh.up, bh.font, bh.bleed, bh.limb
GAME = os.path.join(bh.rh.REPO, "unity", "MoveItGames", "Assets", "Games", "Ring")
bh.PORTRAITS = os.path.join(bh.rh.REPO, "art", "boks", "portraits")
W, H = 2048, 2048
INK, WHITE, CREAM = (50, 38, 70), (255, 255, 255), (255, 247, 232)
RED, BLUE, SUN, GREEN, GREY, CORAL = (242, 68, 58), (42, 120, 234), (255, 201, 60), (62, 180, 110), (150, 146, 170), (255, 112, 74)
bh.NAVY = INK
NAMES = ["Arta", "Beni", "Mira", "Dritan", "Sara", "Genti", "Lori", "Goni", "Elira", "Toni", "Kampioni", "Mbreti"]    # (RingRoster)
FACES = ["you", "you2"] + [n.lower() for n in NAMES]


# ---- the name, as Vrapo!'s and Zana!'s are lettered

def title(height=330):
    vl = load("vrapo_logo", "vrapo", "logo.py")
    arc = vl.arc
    letters = {
        "B": ([[(0.04, 0.04), (0.04, 0.98)], [(0.04, 0.04), (0.30, 0.04)] + arc(0.30, 0.27, 0.23, -90, 90, 20) + [(0.04, 0.50)], [(0.30, 0.50)] + arc(0.32, 0.74, 0.24, -90, 90, 20) + [(0.04, 0.98)]], 0.58),
        "o": ([arc(0.29, 0.70, 0.28, 0, 360, 40)], 0.57),
        "k": ([[(0.04, 0.02), (0.04, 0.98)], [(0.46, 0.43), (0.06, 0.74)], [(0.20, 0.65), (0.50, 0.98)]], 0.50),
        "s": ([[(0.43, 0.50)] + arc(0.24, 0.565, 0.165, -40, -268, 20, 0.135) + arc(0.24, 0.835, 0.185, -90, 140, 20, 0.145)], 0.44),
        "!": ([[(0.15, 0.02), (0.12, 0.58)]], 0.24),
    }
    word, gap, width = "Boks!", 0.220, 0.240
    total = sum(letters[c][1] for c in word) + gap * 4
    ppt = height / 1.52
    p = vl.Piece("logo", int((total + 0.62) * ppt), height, (0.29 * ppt, 0.24 * ppt), ppt)
    x, todo = 0.0, []
    for i, c in enumerate(word):
        strokes, a = letters[c]
        lift, tilt = (-0.02, 0.02, -0.03, 0.02, 0.0)[i], math.radians((-4, 4, -3, 4, 7)[i])
        cx, cy = x + a / 2, 0.60
        turn = lambda q: (cx + (x + q[0] - cx) * math.cos(tilt) - (q[1] - cy) * math.sin(tilt), cy + lift + (x + q[0] - cx) * math.sin(tilt) + (q[1] - cy) * math.cos(tilt))
        todo.append((c, [[turn(q) for q in s] for s in strokes], turn((0.12, 0.92)) if c == "!" else None))
        x += a + gap
    ys = (np.arange(p.H, dtype=np.float32) + 0.5) / p.H
    t = np.clip((ys - 0.14) / 0.62, 0, 1)[:, None, None]
    grad = np.broadcast_to(np.array(vl.hexc("#FF9A5A"), np.float32) * (1 - t) + np.array(vl.hexc("#F23A34"), np.float32) * t, (p.H, p.W, 3))
    for c, strokes, dot in reversed(todo):
        m = np.clip(np.max([p.line_mask(s, width) for s in strokes], 0), 0, 1)
        depth = int(p.units(0.070))
        edge = np.zeros_like(m)
        for k in range(1, depth + 1, max(1, depth // 10)):
            edge = np.maximum(edge, vl.shifted(m, k, k // 3))
        p.paint(vl.dilate(np.maximum(m, edge), p.units(0.052)), color=vl.INK)
        p.paint(edge, color=vl.hexc("#A81F2C"))
        p.paint(m, color=grad)
        p.paint(np.clip(m - vl.shifted(m, int(p.units(0.042)), int(p.units(0.026))), 0, 1), color=(1.0, 0.95, 0.85), alpha=0.75)
    from draw import SS
    pre = np.dstack([p.P, p.A])
    small = pre.reshape(p.H // SS, SS, p.W // SS, SS, 4).mean((1, 3))
    small[..., :3] /= np.maximum(small[..., 3:], 1e-4)
    im = Image.fromarray((np.clip(small, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    # the dot is a glove
    dot = todo[-1][2]
    g = glove(int(0.52 * ppt), SUN, (214, 132, 28))
    cx, cy = (0.29 + dot[0]) * ppt, (0.24 + dot[1]) * ppt
    im.alpha_composite(g, (int(cx - g.width * 0.50), int(cy - g.height * 0.50)))
    return bh.trim(im)


def glove(n, colour, shade, edge=INK):
    """A boxing glove from the side, flat."""
    im, d = canvas(n, n)
    k = n / 100
    q = lambda *b: up(*[v * k for v in b])
    e = 6
    for c, g in ((edge, e), (colour, 0)):
        d.rounded_rectangle(q(16 - g, 8 - g, 88 + g, 66 + g), radius=(29 + g) * k * S, fill=c + (255,))
        d.ellipse(q(8 - g, 24 - g, 42 + g, 66 + g), fill=c + (255,))
        d.polygon(q(26, 56, 80, 56, 76, 76, 30, 76), fill=c + (255,))
        d.rounded_rectangle(q(26 - g, 72 - g, 80 + g, 94 + g), radius=(7 + g) * k * S, fill=(edge if g else CREAM) + (255,))
    d.arc(q(10, 26, 48, 68), -62, 62, fill=shade + (255,), width=int(5 * k * S))
    d.arc(q(22, 14, 82, 62), 200, 262, fill=bh.mix(colour, WHITE, 0.65) + (255,), width=int(5.5 * k * S))
    return down(im)


# ---- the small person, with gloves: seen from behind, as one stands there

def figure(kind, w=300, h=300):
    im, d = canvas(w, h)
    x, y, e = w / 2, 112, 6.5
    dx = {"lean": 34}.get(kind, 0)
    dy = {"duck": 40}.get(kind, 0)

    def body(c, g):
        for s in (-1, 1):
            limb(d, [(x + s * 15 + dx * 0.3, y + 98 + dy * 0.6), (x + s * (26 + dy * 0.7), y + 134 + dy * 0.3), (x + s * 24, y + 174)], c, 23 + g)
        d.line(up((x + dx * 0.3, y + 84 + dy * 0.7), (x + dx, y + 46 + dy)), fill=c + (255,), width=int((62 + g) * S))
        for px, py in ((x + dx * 0.3, y + 84 + dy * 0.7), (x + dx, y + 50 + dy)):
            d.ellipse(up(px - 31 - g / 2, py - 31 - g / 2, px + 31 + g / 2, py + 31 + g / 2), fill=c + (255,))
        d.ellipse(up(x + dx * 1.25 - 29 - g / 2, y - 48 - g / 2 + dy, x + dx * 1.25 + 29 + g / 2, y + 10 + g / 2 + dy), fill=c + (255,))
    # where each glove is: (hand, elbow)
    at = {
        "stand": [((-62, 92), (-52, 70)), ((62, 92), (52, 70))], "guard": [((-31, 4), (-56, 58)), ((31, 4), (56, 58))], "ready": [((-60, -58), (-66, 6)), ((60, -58), (66, 6))],
        "jab": [((-34, 18), (-58, 60)), ((26, -66), (62, 4))], "hook": [((-34, 18), (-58, 60)), ((-8, -70), (98, -6))], "upper": [((-34, 18), (-58, 60)), ((30, -44), (72, 52))],
        "body": [((-34, 18), (-58, 60)), ((58, 46), (62, 62))], "lean": [((-2, 26), (-20, 70)), ((64, 24), (84, 66))], "duck": [((-34, 46), (-60, 92)), ((34, 46), (60, 92))],
    }[kind]

    def arms(c, g):
        for i, ((hx, hy), (ex, ey)) in enumerate(at):
            s = -1 if i == 0 else 1
            limb(d, [(x + dx + s * 27, y + 40 + dy), (x + ex, y + ey), (x + hx, y + hy)], c, 18 + g)
    behind = kind in ("jab", "hook", "body")
    arms(INK, 2 * e)
    body(INK, 2 * e)
    arms(WHITE, 0)
    body(WHITE, 0)
    if kind in ("hook", "upper"):
        # the way the hand goes
        if kind == "hook":
            pts = [(x + 34 + 74 * math.cos(math.radians(a)), y + 6 + 78 * math.sin(math.radians(a))) for a in np.linspace(40, -104, 22)]
        else:
            pts = [(x + 62 - 34 * t * t, y + 78 - 116 * t) for t in np.linspace(0, 1, 16)]
        arrow(d, pts)
    if kind == "jab":
        arrow(d, [(x + 62 - 36 * t, y + 40 - 100 * t) for t in np.linspace(0.05, 1, 10)])
    if kind == "body":
        arrow(d, [(x + 66 - 10 * t, y + 98 - 40 * t) for t in np.linspace(0, 1, 6)])
    im = down(im)
    for i, ((hx, hy), _) in enumerate(at):
        n = 60
        g = glove(n, RED, (178, 36, 44))
        if i == 0:
            g = g.transpose(Image.FLIP_LEFT_RIGHT)
        if kind == "stand":
            g = g.transpose(Image.FLIP_TOP_BOTTOM)
        im.alpha_composite(g, (int(max(0, x + hx - n / 2)), int(max(0, y + hy - n / 2))))
    return bh.trim(im, 1)


def arrow(d, pts):
    for c, g in ((INK, 9), (SUN, 0)):
        d.line(up(*pts), fill=c + (255,), width=int((12 + g) * S), joint="curve")
        q, p = pts[-1], pts[-3]
        m = math.dist(p, q)
        dx, dy = (q[0] - p[0]) / m, (q[1] - p[1]) / m
        r = 18 + g * .7
        d.polygon(up((q[0] - dy * r, q[1] + dx * r), (q[0] + dx * r * 1.3, q[1] + dy * r * 1.3), (q[0] + dy * r, q[1] - dx * r)), fill=c + (255,))


def step_in():
    """Come before the camera: the person between two arrows."""
    im = Image.new("RGBA", (440, 300), (0, 0, 0, 0))
    f = figure("stand")
    im.alpha_composite(f, (220 - f.width // 2, 150 - f.height // 2))
    big, d = canvas(440, 300)
    for s in (-1, 1):
        a = 220 + s * 160
        p = [(a + s * 34, 138), (a + s * 34, 166), (a - s * 2, 166), (a - s * 2, 190), (a - s * 44, 152), (a - s * 2, 114), (a - s * 2, 138)]
        d.line(up(*(p + p[:2])), fill=INK + (255,), width=13 * S, joint="curve")
        d.polygon(up(*p), fill=WHITE + (255,))
    im.alpha_composite(down(big))
    return bh.trim(im, 1)


# ---- furniture

def disc(n, colour, edge=None, wide=6):
    im, d = canvas(n, n)
    d.ellipse(up(1, 1, n - 1, n - 1), fill=(edge or colour) + (255,))
    if edge:
        d.ellipse(up(wide, wide, n - wide, n - wide), fill=colour + (255,))
    return down(im)


def pill(w=96, h=44, colour=WHITE):
    """Round at both ends (nine pieces, corner h / 2)."""
    im, d = canvas(w, h)
    d.rounded_rectangle(up(1, 1, w - 1, h - 1), radius=(h / 2 - 1) * S, fill=colour + (255,))
    return down(im)


def panel(r=30, n=120):
    """A card: cream, a soft step of its own below."""
    im, d = canvas(n, n)
    d.rounded_rectangle(up(2, 6, n - 2, n - 2), radius=r * S, fill=(216, 200, 184, 255))
    d.rounded_rectangle(up(2, 2, n - 2, n - 9), radius=r * S, fill=CREAM + (255,))
    return down(im)


def clock():
    w, h = 184, 116
    im, d = canvas(w, h)
    d.rounded_rectangle(up(2, 7, w - 2, h - 2), radius=30 * S, fill=(216, 200, 184, 255))
    d.rounded_rectangle(up(2, 2, w - 2, h - 9), radius=30 * S, fill=CREAM + (255,))
    return down(im)


def person_icon(d, x, c, k=1.0, y=0):
    d.ellipse(up(x - 15 * k, y + 6 * k, x + 15 * k, y + 37 * k), fill=c + (255,))
    d.pieslice(up(x - 25 * k, y + 41 * k, x + 25 * k, y + 107 * k), 180, 360, fill=c + (255,))


def players(n):
    w, h = (84, 86) if n == 1 else (142, 86)
    im, d = canvas(w, h)
    if n == 1:
        person_icon(d, w / 2, RED, 1.05)
    else:
        person_icon(d, 40, RED, 1.05)
        person_icon(d, 102, BLUE, 1.05)
    return down(im)


def tick():
    n = 50
    im, d = canvas(n, n)
    d.ellipse(up(1, 1, n - 1, n - 1), fill=WHITE + (255,))
    d.ellipse(up(5, 5, n - 5, n - 5), fill=GREEN + (255,))
    d.line(up((14, 26), (22, 34), (36, 17)), fill=WHITE + (255,), width=int(6.5 * S), joint="curve")
    return down(im)


def star(on, n=40):
    im, d = canvas(n, n)
    for c, r in ((INK, n * 0.49), (SUN if on else (190, 184, 204), n * 0.36)):
        pts = [(n / 2 + (r if i % 2 == 0 else r * 0.52) * math.sin(math.pi * i / 5), n * 0.53 - (r if i % 2 == 0 else r * 0.52) * math.cos(math.pi * i / 5)) for i in range(10)]
        d.polygon(up(*pts), fill=c + (255,))
        d.line(up(*(pts + pts[:2])), fill=c + (255,), width=int(n * 0.07 * S), joint="curve")
    return down(im)


def belt(metal, light, dark, w=250, h=120):
    """A champion's belt from the front."""
    im, d = canvas(w, h)
    strap = (92, 44, 60)
    for c, g in ((INK, 6), (strap, 0)):
        d.rounded_rectangle(up(8 - g, h / 2 - 22 - g, w - 8 + g, h / 2 + 22 + g), radius=(14 + g) * S, fill=c + (255,))
    for s in (-1, 1):
        cx = w / 2 + s * 82
        d.ellipse(up(cx - 20, h / 2 - 20, cx + 20, h / 2 + 20), fill=INK + (255,))
        d.ellipse(up(cx - 15, h / 2 - 15, cx + 15, h / 2 + 15), fill=metal + (255,))
    for c, r in ((INK, 56), (metal, 50), (dark, 39), (light, 35)):
        d.ellipse(up(w / 2 - r, h / 2 - r, w / 2 + r, h / 2 + r), fill=c + (255,))
    im = down(im)
    g = glove(50, RED, (178, 36, 44))
    im.alpha_composite(g, (int(w / 2 - 25), int(h / 2 - 26)))
    return im


def lock():
    n = 54
    im, d = canvas(n, n)
    d.arc(up(16, 5, 38, 34), 180, 360, fill=WHITE + (255,), width=6 * S)
    d.line(up((19, 19), (19, 27)), fill=WHITE + (255,), width=6 * S)
    d.line(up((35, 19), (35, 27)), fill=WHITE + (255,), width=6 * S)
    d.rounded_rectangle(up(10, 24, 44, 49), radius=7 * S, fill=WHITE + (255,))
    return down(im)


def ok():
    """The remote's OK, as Vrapo!'s and Zana!'s card with its key."""
    n = 108
    im, d = canvas(n, n)
    d.rounded_rectangle(up(2, 2, n - 2, n - 2), radius=22 * S, fill=INK + (255,))
    d.rounded_rectangle(up(8, 8, n - 8, n - 10), radius=17 * S, fill=WHITE + (255,))
    pts = [(74, 34), (74, 56), (40, 56)]
    d.line(up(*pts), fill=INK + (255,), width=10 * S, joint="curve")
    d.polygon(up((26, 56), (48, 38), (48, 74)), fill=INK + (255,))
    return down(im)


def chevron():
    w, h = 40, 64
    im, d = canvas(w, h)
    p = [(12, 12), (28, h / 2), (12, h - 12)]
    limb(d, p, INK, 20)
    limb(d, p, WHITE, 10)
    return down(im)


# (name: Albanian, English, how it's painted)
WORDS = {
    "Fight": ("Boks!", "Fight!", "call"), "Down": ("Rrëzim!", "Down!", "call"), "Ko": ("K.O.!", "K.O.!", "ko"), "Won": ("Fitove!", "You win!", "won"), "Lost": ("Humbe", "You lose", "lost"), "Draw": ("Barazim", "Draw", "lost"),
    "WinsRed": ("Fitoi e kuqja!", "Red wins!", "won"), "WinsBlue": ("Fitoi e kaltra!", "Blue wins!", "wonblue"), "Champion": ("Kampion!", "Champion!", "won"), "LastRound": ("Raundi i fundit", "Last round", "round"),
}


def paint(word, kind):
    if kind == "call":
        return bh.call(word, 150, WHITE, CORAL, rim=12, depth=7)
    if kind == "ko":
        return bh.call(word, 230, SUN, RED, rim=17, depth=11)
    if kind == "won":
        return bh.call(word, 138, WHITE, RED, rim=11, depth=7)
    if kind == "wonblue":
        return bh.call(word, 138, WHITE, BLUE, rim=11, depth=7)
    if kind == "lost":
        return bh.call(word, 130, WHITE, (128, 122, 156), rim=11, depth=7)
    if kind == "round":
        return bh.call(word, 92, WHITE, INK, rim=8, depth=5)
    if kind == "count":
        return bh.call(word, 200, WHITE, CORAL, rim=15, depth=9)
    if kind == "name":
        return bh.call(word, 50, WHITE, INK, rim=5, depth=2)
    raise KeyError(kind)


def sprites():
    out = {"White": Image.new("RGBA", (24, 24), (255, 255, 255, 255)), "Soft": bh.soft(), "Title": title()}
    out["Panel"], out["Clock"], out["Pill"], out["Badge"], out["Pip"] = panel(), clock(), pill(), disc(132, WHITE), disc(22, WHITE)
    for k in ("stand", "guard", "ready", "jab", "hook", "upper", "body", "lean", "duck"):
        out["Move" + k.capitalize()] = figure(k)
    out["StepIn"], out["Tick"], out["Lock"], out["Ok"], out["Chevron"], out["Star"], out["StarOff"] = step_in(), tick(), lock(), ok(), chevron(), star(True), star(False)
    out["BigStar"], out["BigStarOff"] = star(True, 118), star(False, 118)
    out["One"], out["Two"] = players(1), players(2)
    for i, (m, l, k) in enumerate((((224, 146, 84), (244, 184, 126), (184, 104, 52)), ((206, 214, 228), (238, 242, 250), (150, 160, 182)), ((255, 201, 60), (255, 226, 128), (222, 150, 24)))):
        out[f"Belt{i + 1}"] = belt(m, l, k)
    for f in FACES:
        out["Face" + f.capitalize()] = bh.portrait(f, 128)
    jobs = [(w, kind) for sq, en, kind in WORDS.values() for w in (sq, en)] + [(str(i + 1), "count") for i in range(10)] + [(n, "name") for n in NAMES]
    with Pool(6) as pool:
        done = pool.starmap(paint, jobs, chunksize=3)
    for i, key in enumerate(WORDS):
        out[key + "Sq"], out[key + "En"] = done[2 * i], done[2 * i + 1]
    n = 2 * len(WORDS)
    for i in range(10):
        out[f"Count{i + 1}"] = done[n + i]
    for i, name in enumerate(NAMES):
        out["Name" + name] = done[n + 10 + i]
    for c in "0123456789":
        out["Digit" + c] = bh.text(c, 62, 850, INK)
    out["Colon"] = bh.text(":", 62, 850, INK)
    return out


def nine(im, w, h, corner):
    """A panel of any size out of a small one."""
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    a, b, c = im.width, im.height, corner
    xs, ys = [(0, c, 0, c), (c, a - c, c, w - c), (a - c, a, w - c, w)], [(0, c, 0, c), (c, b - c, c, h - c), (b - c, b, h - c, h)]
    for sx0, sx1, dx0, dx1 in xs:
        for sy0, sy1, dy0, dy1 in ys:
            if dx1 > dx0 and dy1 > dy0:
                out.paste(im.crop((sx0, sy0, sx1, sy1)).resize((dx1 - dx0, dy1 - dy0), Image.BILINEAR), (dx0, dy0))
    return out


def tinted(im, c, a=1.0):
    q = np.asarray(im).astype(np.float32).copy()
    q[..., :3] *= np.array(c, np.float32) / 255
    q[..., 3] *= a
    return Image.fromarray(q.clip(0, 255).astype(np.uint8), "RGBA")


def bar(sp, w, h):
    """The pill at any size."""
    return nine(sp["Pill"], int(w * 44 / h), 44, 22).resize((w, h), Image.LANCZOS)


def bout(sp, picture, foe, colour, health=(0.82, 0.46), seconds=37, two=False):
    """The screen of a bout over a picture, laid out as RingHud does."""
    im = picture.convert("RGBA").resize((1920, 1080), Image.LANCZOS)

    def put(q, x, y, mid=False):
        im.alpha_composite(q, (int(round(x - (q.width / 2 if mid else 0))), int(round(y - (q.height / 2 if mid else 0)))))
    if two:
        im.paste(WHITE + (255,), (957, 0, 963, 1080))
    for s, face, c, hp in ((0, "FaceYou", RED, health[0]), (1, foe, colour, health[1])):
        x0, x1, y = (140, 840, 62) if s == 0 else (1080, 1780, 62)
        put(bar(sp, x1 - x0 + 12, 50), x0 - 6, y - 25)
        put(tinted(bar(sp, x1 - x0, 38), INK), x0, y - 19)
        w = int((x1 - x0) * hp)
        put(tinted(bar(sp, max(40, w), 38), c), x1 - w if s == 0 else x0, y - 19)
        bx = 92 if s == 0 else 1828
        put(sp["Badge"], bx, 78, True)
        put(tinted(sp["Badge"], bh.mix(c, WHITE, 0.55)).resize((118, 118), Image.LANCZOS), bx, 78, True)
        put(sp[face].resize((112, 112), Image.LANCZOS), bx, 76, True)
    if not two:
        n = sp["Name" + foe[4:]]
        put(n, 1748 - n.width, 92)
    put(sp["Clock"], 960, 70, True)
    x = 960 - (sp["Digit0"].width * 3 + 40) / 2
    for ch in f"0:{seconds:02d}":
        g = sp["Colon" if ch == ":" else "Digit" + ch]
        put(g, x + 4, 54 - g.height / 2)
        x += g.width + 6
    for i in range(3):
        put(tinted(sp["Pip"], RED if i < 2 else (214, 200, 190)).resize((17, 17), Image.LANCZOS), 960 + (i - 1) * 26, 102, True)
    return im


def pack(sp, gap=6):
    """Each picture as high up as it fits (the sheet's skyline)."""
    sheet, at = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}
    sky = np.zeros(W // 2, np.int32)
    for name, im in sorted(sp.items(), key=lambda kv: (-kv[1].height, -kv[1].width)):
        same = next((k for k in at if sp[k].size == im.size and sp[k].tobytes() == im.tobytes()), None)
        if same:
            at[name] = at[same]
            continue
        n = (im.width + gap + 1) // 2
        tops = np.lib.stride_tricks.sliding_window_view(sky, n).max(1)
        x = int(tops.argmin())
        y = int(tops[x])
        if y + im.height > H:
            raise SystemExit(f"the sheet is full at {name}")
        sheet.paste(im, (2 * x, y))
        at[name] = (2 * x, y, im.width, im.height)
        sky[x:x + n] = (y + im.height + gap + 1) // 2 * 2
    return sheet, at, int(sky.max())


def write(sheet, at):
    """The sheet for the game and where everything is on it."""
    bh.rh.bleed(sheet).save(os.path.join(GAME, "Art", "boks_ui.png"))
    pic = lambda n: "new RingPicture({}, {}, {}, {})".format(*at[n])
    L = ["// Written by tools/boks/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Ring", "{",
         "    /// <summary>A picture on Boks!'s sheet (boks_ui.png): its place there and its size on a 1080 screen.</summary>",
         "    public readonly struct RingPicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;",
         "        public RingPicture(int x, int y, int w, int h)", "        {",
         f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {H}f, w / {W}f, h / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "",
         "    /// <summary>A word in both languages.</summary>", "    public readonly struct RingWord", "    {", "        readonly RingPicture _sq, _en;",
         "        public RingWord(RingPicture sq, RingPicture en) { _sq = sq; _en = en; }", "        public RingPicture Now => CommonStrings.Albanian ? _sq : _en;", "    }", "",
         "    public static class RingSheet", "    {"]
    words = set()
    for key in WORDS:
        words |= {key + "Sq", key + "En"}
        L.append(f"        public static readonly RingWord Word{key} = new RingWord({pic(key + 'Sq')}, {pic(key + 'En')});")
    for n in sorted(at):
        if n not in words:
            L.append(f"        public static readonly RingPicture {n} = {pic(n)};")
    row = lambda name, names: L.append(f"        public static readonly RingPicture[] {name} = {{ " + ", ".join(names) + " };")
    row("Digits", [f"Digit{i}" for i in range(10)])
    row("Counts", [f"Count{i + 1}" for i in range(10)])
    row("Belts", ["Belt1", "Belt2", "Belt3"])
    L.append("        /// <summary>The opponents, as RingRoster has them.</summary>")
    row("Faces", ["Face" + n for n in NAMES])
    row("Names", ["Name" + n for n in NAMES])
    row("Yours", ["FaceYou", "FaceYou2"])
    L += ["    }", "}", ""]
    open(os.path.join(GAME, "Scripts", "RingSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(L))


def main():
    sp = sprites()
    if "--mock" in sys.argv:
        a = sys.argv[sys.argv.index("--mock") + 1:]
        foe = a[2] if len(a) > 2 else "Genti"
        col = {"Genti": (244, 184, 30), "Lori": (74, 123, 224), "Mbreti": (106, 53, 194), "You2": BLUE}[foe]
        pic = Image.open(a[0])
        if foe == "You2":       # (two halves beside each other)
            other = Image.open(a[0].replace("versus", "back"))
            both = Image.new("RGBA", (pic.width * 2 + 4, pic.height))
            both.paste(pic, (0, 0))
            both.paste(other, (pic.width + 4, 0))
            pic = both
        bout(sp, pic, "Face" + foe, col, two=foe == "You2").convert("RGB").save(a[1], quality=93)
        return
    sheet, at, y = pack(sp)
    print("used", y, "of", H)
    if "--preview" in sys.argv:
        os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
        back = Image.new("RGBA", (W, y), (120, 170, 200, 255))
        back.alpha_composite(sheet.crop((0, 0, W, y)))
        back.convert("RGB").save(os.path.join(HERE, "out", "sheet.png"))
    if "--write" in sys.argv or "--preview" not in sys.argv:
        write(sheet, at)


if __name__ == "__main__":
    main()
