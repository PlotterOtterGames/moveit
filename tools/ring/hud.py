"""Boks!'s screen as one sheet (2026-12-17), after Wii Sports Boxing's: two names with their faces low in the corners, a little
scoreboard in the middle, a pie of health beside a boxer who was just hit, and big letters of fire for the few words there
are. Nothing else is ever on the screen.

Letters: Inter (OFL), as it comes with Blender; the words are painted here, the game has no font of its own.
python tools/ring/hud.py [--preview]  ->  Assets/Games/Ring/Art/ring_ui.png and Scripts/RingSheet.cs (where everything is)
"""
import glob
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RING = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Ring")
PORTRAITS = os.path.join(REPO, "art", "ring", "portraits")
FONT = glob.glob(r"C:\Program Files\Blender Foundation\Blender *\*\datafiles\fonts\Inter.woff2")[-1]
W, H = 2048, 2048
S = 3  # drawn this much bigger first

BLUE, STONE = (0, 140, 255), (176, 171, 153)


def font(size, weight):
    f = ImageFont.truetype(FONT, size)
    f.set_variation_by_axes([32 if size > 40 else 20, weight])
    return f


def down(im):
    """Back to its size, its colours weighed by how much they show."""
    a = np.asarray(im).astype(np.float32)
    al = a[..., 3:] / 255
    pre = np.concatenate([a[..., :3] * al, a[..., 3:]], -1)
    h, w = a.shape[0] // S, a.shape[1] // S
    pre = pre[:h * S, :w * S].reshape(h, S, w, S, 4).mean((1, 3))
    al = np.maximum(pre[..., 3:] / 255, 1e-4)
    rgb = np.where(pre[..., 3:] > 0.2, pre[..., :3] / al, 0)
    return Image.fromarray(np.clip(np.concatenate([rgb, pre[..., 3:]], -1) + 0.5, 0, 255).astype(np.uint8), "RGBA")


def bleed(im, rounds=6):
    """The colour goes on a little under the clear: no dark seam when it's drawn smaller or turned."""
    a = np.asarray(im).astype(np.float32)
    rgb, al = a[..., :3].copy(), a[..., 3]
    known = (al > 0).astype(np.float32)
    for _ in range(rounds):
        k = np.ones((3, 3), np.float32)
        w = cv2.filter2D(known, -1, k, borderType=cv2.BORDER_CONSTANT)
        c = np.stack([cv2.filter2D(rgb[..., i] * known, -1, k, borderType=cv2.BORDER_CONSTANT) for i in range(3)], -1)
        new = (known == 0) & (w > 0)
        rgb[new] = (c[new].T / w[new]).T
        known[new] = 1
    return Image.fromarray(np.dstack([rgb, al]).clip(0, 255).astype(np.uint8), "RGBA")


def canvas(w, h):
    im = Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def up(*v):
    return [x * S for x in v] if not isinstance(v[0], (tuple, list)) else [(x * S, y * S) for x, y in v]


# ---- words

def text(word, size, weight, colour, pad=4):
    f = font(size * S, weight)
    x0, y0, x1, y1 = f.getbbox(word)
    asc = font(size * S, weight).getbbox("ËHg")
    im = Image.new("RGBA", (x1 - x0 + 2 * pad * S, asc[3] - asc[1] + 2 * pad * S), (0, 0, 0, 0))
    ImageDraw.Draw(im).text((pad * S - x0, pad * S - asc[1]), word, font=f, fill=colour + (255,))
    return down(im)


def noise(h, w, seed):
    rnd = np.random.default_rng(seed)
    out, amp = np.zeros((h, w), np.float32), 1.0
    for cells in (3, 6, 12, 24):
        g = rnd.random((cells + 2, max(3, int(cells * w / h * 1.4)) + 2)).astype(np.float32)
        out += amp * cv2.resize(g, (w, h), interpolation=cv2.INTER_CUBIC)
        amp *= 0.55
    return (out - out.min()) / (out.max() - out.min())


def fire(h, w, seed):
    """Yellow at the foot, red at the top, licking up."""
    y = np.linspace(0, 1, h)[:, None].repeat(w, 1)  # 0 the top
    n = noise(h, w, seed)
    t = np.clip(y * 1.15 + (n - 0.5) * 0.75, 0, 1)
    stops = [(0.0, (226, 40, 8)), (0.35, (255, 92, 14)), (0.65, (255, 164, 28)), (0.88, (255, 232, 96)), (1.0, (255, 250, 196))]
    rgb = np.zeros((h, w, 3), np.float32)
    for c in range(3):
        rgb[..., c] = np.interp(t, [s[0] for s in stops], [s[1][c] for s in stops])
    return rgb


def mask_of(word, size, weight=900, spread=0, apart=0):
    f = font(size, weight)
    if apart:  # each letter by itself, further from the next
        h = f.getbbox(word)
        pad, x = 10 * S, 0.0
        im = Image.new("L", (h[2] - h[0] + 2 * pad + apart * len(word) + 40 * S, h[3] - h[1] + 2 * pad), 0)
        d = ImageDraw.Draw(im)
        for i, c in enumerate(word):
            d.text((pad - h[0] + x, pad - h[1]), c, font=f, fill=255, stroke_width=spread, stroke_fill=255)
            x += f.getlength(word[:i + 1]) - f.getlength(word[:i]) + apart
        a = np.asarray(im)
        return a[:, :int(np.nonzero(a.max(0))[0].max()) + pad]
    x0, y0, x1, y1 = f.getbbox(word)
    pad = 10 * S
    im = Image.new("L", (x1 - x0 + 2 * pad, y1 - y0 + 2 * pad), 0)
    ImageDraw.Draw(im).text((pad - x0, pad - y0), word, font=f, fill=255, stroke_width=spread, stroke_fill=255)
    return np.asarray(im)


def burning(word, size):
    """A word of fire: glassy red outside, a bright line inside it, then the flames (all of it lets the ring through)."""
    m = mask_of(word, size * S, spread=2 * S)
    h, w = m.shape
    inside = cv2.distanceTransform((m > 127).astype(np.uint8), cv2.DIST_L2, 5) / S
    rim, line = 5.5, 2.6
    f = fire(h, w, len(word) * 7 + ord(word[0]))
    core = np.clip(inside - rim, 0, 1)[..., None]
    bright = (np.clip(inside - rim + line, 0, 1) * np.clip(rim + 0.6 - inside, 0, 1))[..., None]
    rgb = np.array([255, 108, 66], np.float32) * (1 - core) + f * core
    rgb = rgb * (1 - bright) + np.array([255, 226, 160], np.float32) * bright
    al = 0.62 * (1 - core[..., 0]) + 0.90 * core[..., 0]
    al = np.maximum(al, bright[..., 0] * 0.97) * (m / 255)
    return down(Image.fromarray(np.dstack([rgb, al * 255]).clip(0, 255).astype(np.uint8), "RGBA"))


def solid(word, size, face=((255, 255, 255), (214, 226, 236)), side=((214, 168, 10), (120, 84, 0)), edge=(246, 214, 60), depth=11):
    """White letters with thick golden sides: the word at the end of a bout."""
    m = mask_of(word, size * S, spread=3 * S, apart=7 * S)
    h, w = m.shape
    pad = depth * S
    out = np.zeros((h + pad, w + pad, 4), np.float32)

    def over(mask, rgb, dx, dy):
        a = (mask.astype(np.float32) / 255)[..., None]
        part = out[dy:dy + h, dx:dx + w]
        part[..., :3] = part[..., :3] * (1 - a) + rgb * a
        part[..., 3:] = part[..., 3:] * (1 - a) + 255 * a
    for d in range(pad, 0, -1):
        t = d / pad
        over(m, np.array([side[0][c] + (side[1][c] - side[0][c]) * t for c in range(3)], np.float32), d, int(d * 0.75))
    over(m, np.array(edge, np.float32), 0, 0)
    inner = cv2.erode(m, np.ones((3, 3), np.uint8), iterations=int(2.6 * S))
    y = np.linspace(0, 1, h)[:, None, None]
    grad = np.array(face[0], np.float32) * (1 - y) + np.array(face[1], np.float32) * y
    over(inner, np.broadcast_to(grad, (h, w, 3)), 0, 0)
    return down(Image.fromarray(out.clip(0, 255).astype(np.uint8), "RGBA"))


def versus():
    """VS. in fire with a steel rim."""
    m = mask_of("VS", 196 * S, weight=800, spread=5 * S, apart=14 * S)
    h, w = m.shape
    inner = cv2.erode(m, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)), iterations=int(6.0 * S))
    y = np.linspace(0, 1, h)[:, None, None]
    steel = np.array([250, 250, 250], np.float32) * (1 - y) + np.array([120, 118, 116], np.float32) * y
    lip = cv2.erode(m, np.ones((3, 3), np.uint8), iterations=int(2 * S))[..., None] / 255
    rgb = steel * (1 - lip) + (np.array([176, 172, 166], np.float32) * (1 - y * 0.2)) * lip
    i = inner[..., None] / 255
    rgb = rgb * (1 - i) + fire(h, w, 4) * i
    return down(Image.fromarray(np.dstack([rgb, m]).clip(0, 255).astype(np.uint8), "RGBA"))


# ---- the furniture

def strip(colour):
    """A name's place: a slab from the screen's edge, cut aslant, and a thin line running on under the name."""
    im, d = canvas(616, 54)
    d.polygon(up((0, 0), (216, 0), (246, 44), (616 - 4, 44), (616, 54), (0, 54)), fill=colour + (255,))
    return down(im)


ORANGE, EMBER, SOOT = (255, 92, 10), (158, 62, 18), (40, 37, 37)


def board():
    """The scoreboard: black, eight-sided, an orange line inside, a steel bar each side."""
    w, h = 282, 186
    im, d = canvas(w, h)
    for x0, x1 in ((6, 32), (w - 32, w - 6)):  # the bars, round
        for x in range(x0 * S, x1 * S):
            t = (x / S - x0) / (x1 - x0)
            g = int(70 + 185 * math.exp(-((t - 0.38) / 0.22) ** 2) + 60 * math.exp(-((t - 0.86) / 0.08) ** 2))
            d.line([(x, 26 * S), (x, (h - 24) * S)], fill=(min(255, g),) * 3 + (255,))
    body = [(30, 30), (86, 6), (w - 86, 6), (w - 30, 30), (w - 30, h - 30), (w - 86, h - 6), (86, h - 6), (30, h - 30)]
    cap = [(2, 28), (30, 18), (78, 0), (w - 78, 0), (w - 30, 18), (w - 2, 28), (w - 2, 36), (w - 30, 34), (w - 86, 14), (86, 14), (30, 34), (2, 36)]
    d.polygon(up(*cap), fill=(16, 15, 16, 255))
    d.polygon(up(*[(x, h - y) for x, y in cap]), fill=(16, 15, 16, 255))
    d.line(up((4, 27), (30, 17), (79, 1), (w - 79, 1), (w - 30, 17), (w - 4, 27)), fill=(150, 150, 152, 255), width=2 * S, joint="curve")
    d.polygon(up(*body), fill=(12, 10, 10, 255))
    line = [(41, 36), (90, 16), (w - 90, 16), (w - 41, 36), (w - 41, h - 36), (w - 90, h - 16), (90, h - 16), (41, h - 36), (41, 36), (90, 16)]
    d.line(up(*line), fill=ORANGE + (255,), width=4 * S, joint="curve")
    return down(im)


def round_disc(n, lit):
    im, d = canvas(46, 46)
    d.ellipse(up(1, 1, 45, 45), fill=(ORANGE if lit else EMBER) + (255,))
    if lit:
        g = Image.new("RGBA", im.size, (0, 0, 0, 0))
        ImageDraw.Draw(g).ellipse(up(5, 2, 37, 26), fill=(255, 250, 240, 235))
        im.alpha_composite(g.filter(ImageFilter.GaussianBlur(4 * S)))
        m = Image.new("L", im.size, 0)
        ImageDraw.Draw(m).ellipse(up(1, 1, 45, 45), fill=255)
        im.putalpha(Image.fromarray(np.minimum(np.asarray(im.getchannel("A")), np.asarray(m))))
        d = ImageDraw.Draw(im)
    d.text((23 * S, 23.5 * S), str(n), font=font(31 * S, 600), fill=(28, 10, 4, 255), anchor="mm")
    return down(im)


GLYPHS = {  # 6 wide, 9 tall, thick as Wii's
    "0": ".####.|######|##..##|##..##|##..##|##..##|##..##|######|.####.", "1": "..##..|.###..|####..|..##..|..##..|..##..|..##..|######|######",
    "2": ".####.|######|##..##|....##|...###|..###.|.###..|######|######", "3": ".####.|######|##..##|....##|..###.|....##|##..##|######|.####.",
    "4": "...##.|..###.|.####.|##.##.|##.##.|######|######|...##.|...##.", "5": "######|######|##....|#####.|######|....##|##..##|######|.####.",
    "6": ".####.|######|##..##|##....|#####.|##..##|##..##|######|.####.", "7": "######|######|....##|...##.|...##.|..##..|..##..|..##..|..##..",
    "8": ".####.|######|##..##|##..##|.####.|##..##|##..##|######|.####.", "9": ".####.|######|##..##|##..##|.#####|....##|##..##|######|.####.",
}


def lamps_digit(ch):
    """A digit in small square lamps, the dark ones showing too."""
    step, size = 7.6, 6.2
    rows = GLYPHS[ch].split("|") if ch != ":" else None
    cols = 6 if rows else 2
    im, d = canvas(int(cols * step + 4), int(9 * step + 4))
    for r in range(9):
        for c in range(cols):
            on = rows[r][c] == "#" if rows else r in (2, 3, 6, 7)
            if not rows and not on:
                continue
            x, y = 2 + c * step, 2 + r * step
            d.rounded_rectangle(up(x, y, x + size, y + size), radius=int(1.4 * S), fill=(ORANGE if on else SOOT) + (255,))
            if on:
                d.rounded_rectangle(up(x + 1.4, y + 1.2, x + 4.4, y + 3.4), radius=S, fill=(255, 150, 70, 255))
    return down(im)


def pie_back():
    n = 168
    im, d = canvas(n, n)
    d.ellipse(up(1, 1, n - 1, n - 1), fill=(16, 18, 22, 168))
    d.ellipse(up(1, 1, n - 1, n - 1), outline=(8, 8, 10, 235), width=4 * S)
    return down(im)


def pie_slice():
    """A twentieth of the pie, from straight up to 18 degrees on; white, the game colours it. Its corner is the pie's middle:
    the sprite's lower left."""
    r = 78
    im, d = canvas(30, r + 2)
    for k in range(60):
        rr = r * (1 - k / 60)
        g = int(255 - 62 * (1 - abs(2 * (rr / r) - 1.0) ** 2.0) * 0.35) if rr < r - 4 else 255
        pts = [(0, r + 2)] + [(rr * math.sin(math.radians(a)), r + 2 - rr * math.cos(math.radians(a))) for a in np.linspace(0, 18.6, 8)]
        d.polygon(up(*pts), fill=(g, g, g, 255))
    return down(im)


def pie_lines():
    n = 168
    im, d = canvas(n, n)
    for k in range(10):
        a = math.radians(36 * k)
        d.line(up((n / 2, n / 2), (n / 2 + 80 * math.sin(a), n / 2 - 80 * math.cos(a))), fill=(8, 8, 12, 225), width=int(2.4 * S))
    d.arc(up(3, 3, n - 3, n - 3), 0, 360, fill=(8, 8, 12, 225), width=int(3 * S))
    g = Image.new("RGBA", im.size, (0, 0, 0, 0))  # a soft light along its upper edge: a glass
    ImageDraw.Draw(g).arc(up(11, 11, n - 11, n - 11), 195, 320, fill=(255, 255, 255, 120), width=6 * S)
    im.alpha_composite(g.filter(ImageFilter.GaussianBlur(3 * S)))
    return down(im)


def glow():
    n = 160
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    x, y = (x - n / 2 + 0.5) / (n / 2), (y - n / 2 + 0.5) / (n / 2)
    r, a = np.hypot(x, y), np.arctan2(y, x)
    star = np.clip(1 - r, 0, 1) ** 2.4 * (0.55 + 0.45 * np.abs(np.cos(a * 5)) ** 3) + np.clip(1 - r * 2.6, 0, 1) ** 1.2
    return Image.fromarray(np.dstack([np.full((n, n, 3), 255, np.float32), np.clip(star, 0, 1) * 255]).astype(np.uint8), "RGBA")


def bolt():
    """The lightning between the two before a bout."""
    w, h = 300, 760
    rnd = np.random.default_rng(12)

    def path(jag, x0, steps):
        xs = np.cumsum(rnd.uniform(-1, 1, steps)) * jag
        xs = xs - np.linspace(xs[0], xs[-1], steps)
        return [(x0 + xs[i], h * i / (steps - 1)) for i in range(steps)]
    core, thin = Image.new("L", (w, h), 0), Image.new("L", (w, h), 0)
    ImageDraw.Draw(core).line(path(11, w / 2, 15), fill=255, width=15, joint="curve")
    for k in range(3):
        ImageDraw.Draw(thin).line(path(17, w / 2 + (k - 1) * 12, 19), fill=210, width=3, joint="curve")
    blur = lambda im, r: np.asarray(im.filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255
    c, t = blur(core, 1.4), blur(thin, 0.8)
    halo = blur(core, 13) * 1.5 + blur(core, 34) * 1.9
    al = np.clip(c + t + halo * 0.85, 0, 1)
    rgb = np.array([118, 74, 255], np.float32) * (1 - np.clip(halo, 0, 1)[..., None]) + np.array([150, 120, 255], np.float32) * np.clip(halo, 0, 1)[..., None]
    k = np.clip(c + t, 0, 1)[..., None]
    rgb = rgb * (1 - k) + np.array([232, 246, 255], np.float32) * k
    return Image.fromarray(np.dstack([rgb, al * 255]).clip(0, 255).astype(np.uint8), "RGBA")


def plate(colour, left):
    """A name's plate before the bout: black, fine lines in it, cut aslant at the middle of the screen."""
    w, h = 860, 150
    im, d = canvas(w, h)
    d.polygon(up((0, 0), (w - 92, 0), (w, h), (0, h)), fill=(10, 11, 14, 214))
    for y in range(44, h - 6, 5):
        d.line(up((0, y), (w - 92 + (y / h) * 92 - 8, y)), fill=(44, 46, 52, 150), width=S)
    d.polygon(up((0, 0), (w - 92, 0), (w - 72, 33), (0, 33)), fill=colour + (255,))
    d.line(up((w - 92, 0), (w - 2, h - 3), (0, h - 3)), fill=colour + (255,), width=6 * S, joint="curve")
    out = down(im)
    return out if left else out.transpose(Image.FLIP_LEFT_RIGHT)


def card():
    """The dark card with a white edge (nine pieces)."""
    n = 96
    im, d = canvas(n, n)
    d.rounded_rectangle(up(1, 1, n - 1, n - 1), radius=18 * S, fill=(255, 255, 255, 255))
    d.rounded_rectangle(up(6, 6, n - 6, n - 6), radius=14 * S, fill=(14, 18, 26, 255))
    return down(im)


def person():
    """Somebody stepping before the screen: a blue figure on pale blue."""
    w, h = 420, 250
    im, d = canvas(w, h)
    d.rounded_rectangle(up(0, 0, w, h), radius=10 * S, fill=(206, 238, 248, 255))
    c = (38, 74, 160, 255)
    d.rounded_rectangle(up(96, 206, 324, 218), radius=6 * S, fill=(150, 200, 220, 255))
    x = 210
    d.ellipse(up(x - 25, 26, x + 25, 78), fill=c)
    d.rounded_rectangle(up(x - 27, 84, x + 27, 156), radius=20 * S, fill=c)
    for s in (-1, 1):
        d.line(up((x + s * 20, 98), (x + s * 44, 122), (x + s * 30, 92)), fill=c, width=15 * S, joint="curve")
        d.ellipse(up(x + s * 30 - 15, 72, x + s * 30 + 15, 104), fill=c)
        d.line(up((x + s * 12, 146), (x + s * 18, 204)), fill=c, width=19 * S)
        d.ellipse(up(x + s * 18 - 12 + s * 4, 196, x + s * 18 + 12 + s * 4, 212), fill=c)
        a = x + s * 118
        d.polygon(up((a - s * 34, 100), (a + s * 0, 126 - 26), (a, 78), (a + s * -34 + s * 0 - s * 0, 122), (a, 166), (a, 144), (a - s * 34, 144)) if False else up((a - s * 30, 122), (a + s * 4, 88), (a + s * 4, 108), (a + s * 34, 108), (a + s * 34, 136), (a + s * 4, 136), (a + s * 4, 156)), fill=(255, 124, 30, 255))
    return down(im)


def arrow():
    im, d = canvas(44, 60)
    d.line(up((32, 8), (12, 30), (32, 52)), fill=(255, 255, 255, 255), width=11 * S, joint="curve")
    for x, y in ((32, 8), (32, 52), (12, 30)):
        d.ellipse(up(x - 5.4, y - 5.4, x + 5.4, y + 5.4), fill=(255, 255, 255, 255))
    return down(im)


def portrait(name, size=150):
    im = Image.open(os.path.join(PORTRAITS, name + ".png")).convert("RGBA")
    a = np.asarray(im).astype(np.float32)
    al = a[..., 3:] / 255
    pre = cv2.resize(np.concatenate([a[..., :3] * al, a[..., 3:]], -1), (size, size), interpolation=cv2.INTER_AREA)
    rgb = np.where(pre[..., 3:] > 0.5, pre[..., :3] / np.maximum(pre[..., 3:] / 255, 1e-4), 0)
    return Image.fromarray(np.concatenate([rgb, pre[..., 3:]], -1).clip(0, 255).astype(np.uint8), "RGBA")


NAMES = ["Arta", "Dritan", "Mira", "Genti", "Lori", "Kampioni", "Mbreti"]


def sprites():
    out = {}
    out["White"] = Image.new("RGBA", (24, 24), (255, 255, 255, 255))
    out["StripYou"], out["StripThem"] = strip(BLUE), strip(STONE).transpose(Image.FLIP_LEFT_RIGHT)
    out["Board"] = board()
    for n in (1, 2, 3):
        out[f"Round{n}"], out[f"Round{n}Lit"] = round_disc(n, False), round_disc(n, True)
    for c in "0123456789":
        out[f"Lamp{c}"] = lamps_digit(c)
    out["LampColon"] = lamps_digit(":")
    out["PieBack"], out["PieSlice"], out["PieLines"], out["Glow"] = pie_back(), pie_slice(), pie_lines(), glow()
    out["PlateYou"], out["PlateThem"], out["Bolt"], out["Versus"] = plate(BLUE, True), plate(STONE, False), bolt(), versus()
    out["Card"], out["Person"], out["Arrow"] = card(), person(), arrow()
    out["Punch"] = portrait("glove", 96)
    for c in "123456789":
        out[f"Fire{c}"] = burning(c, 250)
    out["Fire10"] = burning("10", 250)
    for key, word in (("FireFightSq", "Boks!"), ("FireFightEn", "Fight!"), ("FireDownSq", "Rrëzim!"), ("FireDownEn", "Down!"), ("FireKo", "K.O.")):
        out[key] = burning(word, 215)
    for key, word in (("WonSq", "FITOVE!"), ("WonEn", "YOU WIN!"), ("LostSq", "HUMBE"), ("LostEn", "YOU LOSE"), ("DrawSq", "BARAZIM"), ("DrawEn", "DRAW")):
        out[key] = solid(word, 120) if key.startswith("Won") else solid(word, 120, side=((128, 140, 156), (58, 66, 80)), edge=(190, 202, 216))
    out["FaceYou"] = portrait("you")
    out["NameYouSq"], out["NameYouEn"] = text("Ti", 38, 600, (255, 255, 255)), text("You", 38, 600, (255, 255, 255))
    for n in NAMES:
        out["Face" + n], out["Name" + n] = portrait(n.lower()), text(n, 38, 600, (255, 255, 255))
    out["BackSq"], out["BackEn"] = text("Kthehu para kamerës", 44, 600, (255, 255, 255)), text("Step in front of the camera", 44, 600, (255, 255, 255))
    return out


def main():
    sp = sprites()
    sheet, at = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}
    x = y = tall = 0
    gap = 6
    for name, im in sorted(sp.items(), key=lambda kv: (-kv[1].height, -kv[1].width)):
        if x + im.width + gap > W:
            x, y, tall = 0, y + tall + gap, 0
        if y + im.height > H:
            raise SystemExit(f"the sheet is full at {name}")
        sheet.paste(im, (x, y))
        at[name] = (x, y, im.width, im.height)
        x += im.width + gap
        tall = max(tall, im.height)
    used = y + tall
    sheet = bleed(sheet)
    sheet.save(os.path.join(RING, "Art", "ring_ui.png"))
    lines = ["// Written by tools/ring/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Ring", "{",
             "    /// <summary>A picture on Boks!'s sheet (ring_ui.png): its place there and its size on a 1080 screen.</summary>",
             "    public readonly struct RingPicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;",
             "        public RingPicture(int x, int y, int w, int h)", "        {", f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {H}f, w / {W}f, h / {H}f);", "            W = w;", "            H = h;", "        }", "    }",
             "", "    public static class RingSheet", "    {"]
    lines += [f"        public static readonly RingPicture {n} = new RingPicture({', '.join(map(str, at[n]))});" for n in sorted(at)]
    lines += ["", "        public static readonly RingPicture[] Lamps = { " + ", ".join(f"Lamp{c}" for c in "0123456789") + " };",
              "        public static readonly RingPicture[] Counts = { " + ", ".join(f"Fire{c}" for c in range(1, 11)) + " };",
              "        public static readonly RingPicture[] Rounds = { Round1, Round2, Round3 }, RoundsLit = { Round1Lit, Round2Lit, Round3Lit };",
              "        /// <summary>The opponents as RingRoster has them.</summary>",
              "        public static readonly RingPicture[] Faces = { " + ", ".join("Face" + n for n in NAMES) + " }, Names = { " + ", ".join("Name" + n for n in NAMES) + " };", "    }", "}", ""]
    open(os.path.join(RING, "Scripts", "RingSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    print("sheet used", used, "of", H, "-", len(sp), "pictures")
    if "--preview" in sys.argv:
        out = os.path.join(os.path.dirname(__file__), "out")
        os.makedirs(out, exist_ok=True)
        back = Image.new("RGBA", sheet.size, (112, 150, 166, 255))
        back.alpha_composite(sheet)
        back.convert("RGB").crop((0, 0, W, used)).save(os.path.join(out, "hud.png"))


if __name__ == "__main__":
    main()
