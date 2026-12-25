"""Dueli!'s screen as one sheet (2026-12-25): cream, ink and cherry blossom. A won round is a flower; the two faces stand on a thin line between
their two trees. Letters: Inter (OFL), as it comes with Blender; a big word is cut through by one stroke of a sword. Every word is painted
here, in Albanian and English.

python tools/blade/hud.py [--preview]  ->  Assets/Games/Blade/Art/blade_ui.png, blade_cards.png, Scripts/BladeSheet.cs
"""
import importlib.util
import math
import os
import sys
from multiprocessing import Pool

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("ring_hud", os.path.join(HERE, "..", "ring", "hud.py"))
rh = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rh)
S, canvas, down, up, font, bleed = rh.S, rh.canvas, rh.down, rh.up, rh.font, rh.bleed
BLADE = os.path.join(rh.REPO, "unity", "MoveItGames", "Assets", "Games", "Blade")
PORTRAITS = os.path.join(rh.REPO, "art", "blade", "portraits")
rh.PORTRAITS = PORTRAITS
W, H = 2048, 2048
LEAN = 0.0
BLUE, RED, NAVY, SUN, CORAL, SKY, GREEN = (47, 111, 228), (232, 65, 60), (62, 50, 84), (255, 200, 62), (238, 96, 142), (170, 220, 245), (52, 178, 104)
CREAM, ROSE, ROSE2, PALE = (255, 247, 234), (244, 128, 168), (255, 196, 214), (236, 226, 222)
WHITE = CREAM


def mix(a, b, t):
    return tuple(int(x + (y - x) * t) for x, y in zip(a, b))


def lean(im, k=LEAN):
    """Leant forward."""
    w, h = im.size
    d = int(h * k)
    return im.transform((w + d, h), Image.AFFINE, (1, k, -d, 0, 1, 0), Image.BICUBIC)


def soften(m, r):
    """The corners of a shape rounded off (r pixels of the small picture)."""
    if r <= 0:
        return m
    q = cv2.GaussianBlur(m, (0, 0), r * S)
    return np.clip((q - 0.5) * r * S * 1.6 + 0.5, 0, 1)


def letters(word, size, weight, apart=0, soft=None):
    """The word's shape: a mask with room round it."""
    f = font(size, weight)
    ref = f.getbbox("ËHgp")
    x0, _, x1, _ = f.getbbox(word)
    pad = 14 * S
    apart += int(size * 0.014)
    im = Image.new("L", (x1 - x0 + 2 * pad + apart * len(word), ref[3] - ref[1] + 2 * pad), 0)
    d = ImageDraw.Draw(im)
    for i, c in enumerate(word):   # (each letter where it stands in the whole word, its pair's kerning with it)
        x = pad - x0 + f.getlength(word[:i + 1]) - f.getlength(c) + apart * i
        d.text((x, pad - ref[1]), c, font=f, fill=255)
    return soften(np.asarray(im).astype(np.float32) / 255, size / S * 0.021 if soft is None else soft)


def trim(im, pad=2):
    a = np.asarray(im)[..., 3]
    ys, xs = np.nonzero(a > 3)
    return im.crop((max(0, xs.min() - pad), max(0, ys.min() - pad), min(im.width, xs.max() + pad + 1), min(im.height, ys.max() + pad + 1)))


def flower(n, petals=ROSE, middle=CREAM, turn=0.0, edge=None):
    """A cherry blossom from the front: five petals, each with its notch."""
    im, d = canvas(n, n)
    m = np.zeros((n * S, n * S), np.float32)
    y, x = np.mgrid[0:n * S, 0:n * S].astype(np.float32)
    x, y = (x / (n * S) - 0.5) * 2.08, (y / (n * S) - 0.5) * 2.08
    r, a = np.hypot(x, y), np.arctan2(x, -y) + turn
    q = (a / (2 * math.pi / 5) + 0.5) % 1 - 0.5       # within its petal: -0.5 .. 0.5
    out = 0.60 + 0.38 * np.maximum(0, np.cos(q * math.pi)) ** 0.7 - 0.13 * np.exp(-(q / 0.075) ** 2)
    k = n * S / 2.08
    m = np.clip((out - r) * k + 0.5, 0, 1)
    lines = np.clip(1 - np.abs(np.abs(q) - 0.5) * r * 2 * math.pi / 5 * k / (n * S * 0.016), 0, 1) * (r > 0.2)
    t = np.clip(r, 0, 1)[..., None]
    rgb = np.array(mix(petals, (200, 60, 110), 0.35), np.float32) * (1 - t) + np.array(mix(petals, (255, 255, 255), 0.22), np.float32) * t
    rgb = rgb * (1 - 0.35 * lines[..., None]) + np.array(mix(petals, (170, 60, 110), 0.5), np.float32) * 0.35 * lines[..., None]
    if edge:
        fat = np.clip((out + 0.07 - r) * k + 0.5, 0, 1)
        rgb = rgb * m[..., None] + np.array(edge, np.float32) * (1 - m[..., None])
        m = fat
    c = np.clip((0.17 - r) * k + 0.5, 0, 1)
    for i in range(5):
        b = 2 * math.pi * i / 5 - turn
        c = np.maximum(c, np.clip((0.055 - np.hypot(x - 0.33 * math.sin(b), y + 0.33 * math.cos(b))) * k + 0.5, 0, 1))
    rgb = rgb * (1 - c[..., None]) + np.array(middle, np.float32) * c[..., None]
    return down(Image.fromarray(np.dstack([rgb, m * 255]).clip(0, 255).astype(np.uint8), "RGBA"))


def empty(n):
    """The place of a round not won yet."""
    im, d = canvas(n, n)
    d.ellipse(up(n * 0.24, n * 0.24, n * 0.76, n * 0.76), fill=NAVY + (150,))
    d.ellipse(up(n * 0.31, n * 0.31, n * 0.69, n * 0.69), fill=CREAM + (255,))
    return down(im)


def call(word, size, face=CREAM, under=NAVY, cut=True, bloom=False):
    """A big word: heavy letters, one clean cut across them, the upper part slid along it; a soft shade behind. bloom: the mark's dot is a flower."""
    m = letters(word, size * S, 900, apart=int(size * 0.004 * S), soft=0.6)
    if bloom:
        n, lab, box, mid = cv2.connectedComponentsWithStats((m > 0.5).astype(np.uint8))
        dot = max(range(1, n), key=lambda i: mid[i][0] + 2 * box[i][1])     # (the lowest of the last letter)
        # the mark stands a little apart from the last letter
        stem = max((i for i in range(1, n) if i != dot), key=lambda i: mid[i][0])
        x0, apart = min(box[dot][0], box[stem][0]) - 2, int(size * 0.075 * S)
        m = np.concatenate([m[:, :x0], np.zeros((m.shape[0], apart), m.dtype), m[:, x0:]], 1)
        lab = np.concatenate([lab[:, :x0], np.zeros((lab.shape[0], apart), lab.dtype), lab[:, x0:]], 1)
        cx, cy, dw = mid[dot][0] + apart, mid[dot][1], box[dot][2]
        m = np.where(cv2.dilate((lab == dot).astype(np.uint8), np.ones((9, 9))) > 0, 0, m)
    pad = int(size * 0.24 * S)
    m = cv2.copyMakeBorder(m, pad, pad, pad, pad, cv2.BORDER_CONSTANT)
    h, w = m.shape
    if cut:
        # the cut rises to the right, through the letters' lower half; above it everything has slid along it
        k, gap, slide = -0.085, size * 0.017 * S, size * 0.050 * S
        y, x = np.mgrid[0:h, 0:w].astype(np.float32)
        line = y - (h * 0.555 + k * (x - w / 2))
        f = lambda im, dx, dy: cv2.warpAffine(im, np.float32([[1, 0, dx], [0, 1, dy]]), (w, h))
        upper = f(m, slide, slide * k) * np.clip(-line - gap + 0.5, 0, 1)
        m = np.maximum(m * np.clip(line - gap + 0.5, 0, 1), upper)
    shade = cv2.GaussianBlur(cv2.dilate(m, np.ones((int(size * 0.03 * S) | 1,) * 2)), (0, 0), size * 0.045 * S)
    shade = np.clip(np.roll(shade, int(size * 0.02 * S), 0) * 0.95, 0, 1) * 0.80
    y = np.linspace(0, 1, h)[:, None, None]
    lit = np.array(face, np.float32)
    a = np.maximum(shade, m)
    rgb = np.array(under, np.float32) * (1 - m[..., None]) + lit * m[..., None]
    im = Image.fromarray(np.dstack([rgb, a * 255]).clip(0, 255).astype(np.uint8), "RGBA")
    if bloom:
        n_ = int(dw * 1.95 / S)
        fl = flower(n_, edge=CREAM, turn=0.3).resize((n_ * S, n_ * S), Image.LANCZOS)
        im.alpha_composite(fl, (int(cx + pad - n_ * S / 2 + size * 0.055 * S), int(cy + pad - n_ * S / 2)))
    return trim(down(im))


def text(word, size, weight=700, colour=WHITE, shade=None):
    m = letters(word, size * S, weight)
    h, w = m.shape
    out = np.zeros((h + 6 * S, w + 6 * S, 4), np.float32)
    if shade:
        s = cv2.GaussianBlur(cv2.copyMakeBorder(m, 3 * S, 3 * S, 0, 6 * S, cv2.BORDER_CONSTANT), (0, 0), 1.6 * S) * 0.75
        out[..., :3] = shade
        out[..., 3] = s[:h + 6 * S, :w + 6 * S] * 255
    a = np.zeros(out.shape[:2], np.float32)
    a[:h, :w] = m
    out[..., :3] = out[..., :3] * (1 - a[..., None]) + np.array(colour, np.float32) * a[..., None]
    out[..., 3] = np.maximum(out[..., 3], a * 255)
    return trim(down(Image.fromarray(out.clip(0, 255).astype(np.uint8), "RGBA")))


# ---- furniture

def grad(w, h, a, b, vertical=False):
    t = np.linspace(0, 1, h if vertical else w)
    t = np.broadcast_to(t[:, None] if vertical else t[None, :], (h, w))[..., None]
    return np.array(a, np.float32) * (1 - t) + np.array(b, np.float32) * t


def glow():
    """White, clear in the middle, full at its edge, round corners: laid over a whole half of the screen, tinted."""
    n = 160
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    u, v = np.abs((x + 0.5) / n * 2 - 1), np.abs((y + 0.5) / n * 2 - 1)
    d = np.clip(((u ** 3.2 + v ** 3.2) ** (1 / 3.2) - 0.62) / 0.52, 0, 1)
    a = d * d * (3 - 2 * d)
    return Image.fromarray(np.dstack([np.full((n, n, 3), 255.0), a * 255]).astype(np.uint8), "RGBA")


def tree():
    """An end of the way: one's own old cherry tree."""
    w, h = 104, 104
    im, d = canvas(w, h)
    for grow, bark, bloom in ((4, CREAM, CREAM), (0, (112, 78, 76), ROSE)):
        for a, b, k in (((52, 100), (50, 64), 13), ((50, 68), (28, 46), 8), ((50, 66), (76, 44), 8)):
            d.line(up(a, b), fill=bark + (255,), width=int((k + 2 * grow) * S))
        for x, y, r in ((28, 40, 21), (76, 38, 21), (52, 27, 24), (44, 46, 15), (64, 46, 14)):
            d.ellipse(up(x - r - grow, y - r * 0.80 - grow, x + r + grow, y + r * 0.80 + grow), fill=bloom + (255,))
    for x, y, r in ((24, 33, 10), (72, 31, 10), (50, 18, 12)):
        d.ellipse(up(x - r, y - r * 0.62, x + r, y + r * 0.62), fill=ROSE2 + (255,))
    return down(im)


def panel(fill=CREAM + (250,), edge=None, r=26):
    """A soft card (nine pieces; its corner 40)."""
    n = 128
    im = Image.new("RGBA", (n * S, n * S), (0, 0, 0, 0))
    g = Image.new("L", im.size, 0)
    ImageDraw.Draw(g).rounded_rectangle(up(10, 14, n - 10, n - 6), radius=r * S, fill=120)
    g = g.filter(ImageFilter.GaussianBlur(4 * S))
    im = Image.merge("RGBA", (Image.new("L", im.size, 10), Image.new("L", im.size, 16), Image.new("L", im.size, 50), g))
    top = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(top)
    d.rounded_rectangle(up(8, 8, n - 8, n - 8), radius=r * S, fill=(edge or fill[:3]) + (255,))
    d.rounded_rectangle(up(13, 13, n - 13, n - 13), radius=(r - 5) * S, fill=fill)
    im.alpha_composite(top)
    return down(im)


def button(a, b, r=26):
    n, h = 128, 84
    im, d = canvas(n, h)
    d.rounded_rectangle(up(2, 6, n - 2, h - 1), radius=r * S, fill=tuple(int(v * 0.78) for v in b) + (255,))
    m = Image.new("L", im.size, 0)
    ImageDraw.Draw(m).rounded_rectangle(up(2, 1, n - 2, h - 8), radius=r * S, fill=255)
    g = Image.fromarray(grad(n * S, h * S, a, b, True).astype(np.uint8), "RGB")
    im.paste(g, (0, 0), m)
    return down(im)


def arrow_big():
    """Which way to cut: points right; orange, a white edge."""
    w, h = 300, 190
    im = Image.new("L", (w * S, h * S), 0)
    ImageDraw.Draw(im).polygon(up((24, 64), (160, 64), (160, 20), (276, 95), (160, 170), (160, 126), (24, 126)), fill=255)
    m = np.asarray(im).astype(np.float32) / 255
    el = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    core = soften(cv2.erode(m, el(5 * S)), 3.2)
    white = soften(cv2.dilate(m, el(4 * S)), 3.0)
    dark = soften(cv2.dilate(m, el(9 * S)), 3.0)
    rgb = np.broadcast_to(np.array(NAVY, np.float32), (h * S, w * S, 3)).copy()
    for a, c in ((white, WHITE), (core, CORAL)):
        rgb = rgb * (1 - a[..., None]) + np.array(c, np.float32) * a[..., None]
    return down(Image.fromarray(np.dstack([rgb, dark * 255]).clip(0, 255).astype(np.uint8), "RGBA"))


def check():
    n = 170
    im, d = canvas(n, n)
    p = up((28, 92), (66, 130), (142, 40))
    for c, w in ((NAVY, 50), (WHITE, 40), (GREEN, 26)):
        d.line(p, fill=c + (255,), width=w * S, joint="curve")
        for x, y in (p[0], p[2]):
            d.ellipse((x - w * S / 2, y - w * S / 2, x + w * S / 2, y + w * S / 2), fill=c + (255,))
    return down(im)


def caution():
    """Too soon, the wrong way: a yellow card."""
    n = 170
    im, d = canvas(n, n)
    tri = lambda e: up((n / 2, 10 + e * 1.25), (n - 6 - e * 1.1, n - 18 - e * 0.62), (6 + e * 1.1, n - 18 - e * 0.62))
    for e, c in ((0, NAVY), (9, WHITE), (17, SUN)):
        pts = tri(e)
        d.polygon(pts, fill=c + (255,))
        d.line(pts + pts[:2], fill=c + (255,), width=10 * S, joint="curve")
    d.rounded_rectangle(up(n / 2 - 8, 60, n / 2 + 8, 108), radius=7 * S, fill=NAVY + (255,))
    d.ellipse(up(n / 2 - 9, 116, n / 2 + 9, 134), fill=NAVY + (255,))
    return down(im)


def bead(c, l):
    n = 40
    im, d = canvas(n, n)
    d.ellipse(up(1, 1, n - 1, n - 1), fill=WHITE + (255,))
    d.ellipse(up(5, 5, n - 5, n - 5), fill=c + (255,))
    if l:
        d.ellipse(up(10, 8, 24, 18), fill=l + (255,))
    return down(im)


def lock():
    w, h = 72, 84
    im, d = canvas(w, h)
    d.arc(up(17, 8, w - 17, 60), 180, 360, fill=WHITE + (255,), width=9 * S)
    d.line(up((21.5, 34), (21.5, 46)), fill=WHITE + (255,), width=9 * S)
    d.line(up((w - 21.5, 34), (w - 21.5, 46)), fill=WHITE + (255,), width=9 * S)
    d.rounded_rectangle(up(8, 40, w - 8, h - 6), radius=10 * S, fill=WHITE + (255,))
    d.ellipse(up(w / 2 - 6, 50, w / 2 + 6, 62), fill=NAVY + (255,))
    d.rounded_rectangle(up(w / 2 - 3, 56, w / 2 + 3, 70), radius=3 * S, fill=NAVY + (255,))
    return down(im)


def chevron():
    return rh.arrow()


def players(n):
    w, h = 84 if n == 1 else 122, 78
    im, d = canvas(w, h)
    cols = [WHITE] if n == 1 else [WHITE, WHITE]
    for i, c in enumerate(cols):
        x = w / 2 + (i - (n - 1) / 2) * 46
        d.ellipse(up(x - 15, 6, x + 15, 38), fill=c + (255,))
        d.pieslice(up(x - 25, 42, x + 25, 108), 180, 360, fill=c + (255,))
    return down(im)


# ---- how: a blue figure, its sword, an arrow

def limb(d, pts, c, w):
    d.line(up(*pts), fill=c + (255,), width=int(w * S), joint="curve")
    for x, y in pts:
        d.ellipse(up(x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=c + (255,))


def how(kind):
    """Seen from behind, as the player stands: guard = both hands up, apart, the blade between them; cut = one swings."""
    w, h = 300, 270
    im, d = canvas(w, h)
    c, x = BLUE, 150

    def body(d):
        limb(d, [(x - 15, 178), (x - 22, 250)], c, 21)
        limb(d, [(x + 15, 178), (x + 22, 250)], c, 21)
        d.rounded_rectangle(up(x - 31, 96, x + 31, 188), radius=24 * S, fill=c + (255,))
        d.ellipse(up(x - 31, 24, x + 31, 88), fill=c + (255,))
    if kind == "guard":
        body(d)
        for s in (-1, 1):
            limb(d, [(x + s * 26, 108), (x + s * 66, 128), (x + s * 82, 82)], c, 18)
        d.line(up((x - 122, 74), (x + 122, 74)), fill=PALE + (255,), width=19 * S)
        d.line(up((x - 119, 74), (x + 119, 74)), fill=CORAL + (255,), width=12 * S)
        for s in (-1, 1):
            d.ellipse(up(x + s * 82 - 15, 60, x + s * 82 + 15, 90), fill=c + (255,))
    else:
        body(d)
        limb(d, [(x - 26, 110), (x - 52, 150), (x - 34, 176)], c, 18)
        hx, hy = x + 74, 84
        limb(d, [(x + 26, 108), (x + 62, 120), (hx, hy)], c, 18)
        d.line(up((hx - 8, hy + 14), (hx + 40, hy - 74)), fill=PALE + (255,), width=17 * S)
        d.line(up((hx - 6, hy + 11), (hx + 38, hy - 71)), fill=CORAL + (255,), width=10 * S)
        d.ellipse(up(hx - 15, hy - 15, hx + 15, hy + 15), fill=c + (255,))
        # its way: a fat arrow curving across, thin at its start
        pts, half = [], []
        for i in range(25):
            t = i / 24
            a = math.radians(-34 + 150 * t)
            pts.append((x - 6 + 128 * math.cos(a), 116 + 78 * math.sin(a)))
            half.append(3 + 12 * t)
        left, right = [], []
        for i in range(25):
            p, q = pts[max(0, i - 1)], pts[min(24, i + 1)]
            m = math.dist(p, q)
            nx, ny = -(q[1] - p[1]) / m, (q[0] - p[0]) / m
            left.append((pts[i][0] + nx * half[i], pts[i][1] + ny * half[i])); right.append((pts[i][0] - nx * half[i], pts[i][1] - ny * half[i]))
        q, p = pts[-1], pts[-3]
        m = math.dist(p, q)
        dx, dy = (q[0] - p[0]) / m, (q[1] - p[1]) / m
        head = [(q[0] - dy * 29, q[1] + dx * 29), (q[0] + dx * 38, q[1] + dy * 38), (q[0] + dy * 29, q[1] - dx * 29)]
        for g, col in ((6, CREAM), (0, NAVY)):
            d.polygon(up(*(left + right[::-1])), fill=col + (255,))
            if g:
                d.line(up(*(left + right[::-1] + left[:1])), fill=col + (255,), width=2 * g * S, joint="curve")
            d.polygon(up(*head), fill=col + (255,))
            if g:
                d.line(up(*(head + head[:2])), fill=col + (255,), width=2 * g * S, joint="curve")
    return down(im)


def remote(kind):
    """The remote's keys: arrows, OK."""
    n = 64
    im, d = canvas(n, n)
    d.ellipse(up(2, 2, n - 2, n - 2), fill=NAVY + (255,))
    d.ellipse(up(2, 2, n - 2, n - 2), outline=WHITE + (255,), width=4 * S)
    if kind == "ok":
        d.text((n * S / 2, n * S / 2), "OK", font=font(25 * S, 800), fill=WHITE + (255,), anchor="mm")
    else:
        for a in ((0, 180) if kind == "lr" else (90, 270)):
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            t = lambda x, y: (n / 2 + x * c - y * s, n / 2 + x * s + y * c)
            d.polygon(up(t(23, 0), t(10, -10), t(10, 10)), fill=WHITE + (255,))
    return down(im)


def person():
    w, h = 330, 230
    im, d = canvas(w, h)
    x = w / 2
    d.ellipse(up(x - 84, 196, x + 84, 224), fill=(214, 226, 178, 255))
    limb(d, [(x - 14, 150), (x - 18, 206)], BLUE, 20); limb(d, [(x + 14, 150), (x + 18, 206)], BLUE, 20)
    d.rounded_rectangle(up(x - 28, 80, x + 28, 162), radius=22 * S, fill=BLUE + (255,))
    d.ellipse(up(x - 28, 12, x + 28, 72), fill=BLUE + (255,))
    for s in (-1, 1):
        limb(d, [(x + s * 24, 92), (x + s * 44, 128), (x + s * 38, 154)], BLUE, 16)
        a = x + s * 118
        d.polygon(up((a - s * 34, 118), (a + s * 4, 84), (a + s * 4, 104), (a + s * 34, 104), (a + s * 34, 132), (a + s * 4, 132), (a + s * 4, 152)), fill=CORAL + (255,))
    return down(im)


def portrait(name, size):
    """The head (art/blade/people.py's picture of them), without the shoulders under it."""
    a = np.asarray(Image.open(os.path.join(PORTRAITS, name + ".png")).convert("RGBA")).astype(np.float32).copy()
    n = a.shape[0]
    a[..., 3] *= np.clip((n * 0.945 - np.arange(n)) / 3, 0, 1)[:, None]
    al = a[..., 3:] / 255
    pre = cv2.resize(np.concatenate([a[..., :3] * al, a[..., 3:]], -1), (size, size), interpolation=cv2.INTER_AREA)
    rgb = np.where(pre[..., 3:] > 0.5, pre[..., :3] / np.maximum(pre[..., 3:] / 255, 1e-3), 0)
    return Image.fromarray(np.concatenate([rgb, pre[..., 3:]], -1).clip(0, 255).astype(np.uint8), "RGBA")


def silhouette(name, size):
    im = portrait(name, size)
    a = np.asarray(im).copy()
    a[..., :3] = (214, 200, 206)
    return Image.fromarray(a, "RGBA")


def play_marks():
    w, h = 96, 46
    im, d = canvas(w, h)
    for i in range(3):
        x = 4 + i * 30
        d.polygon(up((x, 4), (x + 30, h / 2), (x, h - 4)), fill=(ROSE if i == 2 else WHITE) + (255,))
    return down(im)


def soft():
    n = 128
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    r = np.hypot((x - n / 2 + .5) / (n / 2), (y - n / 2 + .5) / (n / 2))
    a = np.clip(1 - r, 0, 1) ** 1.8
    return Image.fromarray(np.dstack([np.full((n, n, 3), 255, np.float32), a * 255]).astype(np.uint8), "RGBA")


WORDS = {   # name: (Albanian, English, how it's painted)
    "Round1": ("Raundi 1", "Round 1", "round"), "Round2": ("Raundi 2", "Round 2", "round"), "Round3": ("Raundi 3", "Round 3", "round"),
    "Ready": ("Gati", "Ready", "ready"), "Fight": ("Lufto!", "Fight!", "fight"), "LastHit": ("Goditja e fundit!", "Last hit!", "last"),
    "Won": ("Fitove!", "You win!", "won"), "Lost": ("Humbe", "You lose", "lost"), "Wins": ("Fitoi!", "Wins!", "won"), 
    "ModeDuel": ("Dueli", "Duel", "mode"), "ModeCut": ("Prerja", "Cutting", "mode"),
    "Again": ("Përsëri", "Again", "button"), "Next": ("Tjetri", "Next", "button"), "Menu": ("Menuja", "Menu", "button"), "Start": ("Nis", "Start", "button"),
    "Replay": ("Përsëritje", "Replay", "small"), "NewFoe": ("Kundërshtar i ri!", "New opponent!", "small"), 
    "HowGuard": ("Dy duart larg: mbrohu", "Both hands apart: guard", "ink"), "HowCut": ("Tunde shpejt: godit", "Swing fast: strike", "ink"), "HowSlice": ("Pre nga tregon shigjeta", "Cut the arrow's way", "ink"),
    "Back": ("Kthehu para kamerës", "Step in front of the camera", "ink"), "BothIn": ("Dy lojtarë, krah për krah", "Two players, side by side", "ink"),
    "You": ("Ti", "You", "name"), "P1": ("Lojtari 1", "Player 1", "name"), "P2": ("Lojtari 2", "Player 2", "name"),
}
NAMES = ["Ari", "Bora", "Niko", "Lea", "Tomi", "Dea", "Maks"]       # (BladeRoster)
FACES = ["you", "you2"] + [n.lower() for n in NAMES]


def paint(word, kind):
    big = {"round": (60, CREAM), "ready": (118, CREAM), "fight": (150, CREAM), "last": (108, CREAM), "won": (170, CREAM), "lost": (158, (226, 214, 232)), "name": (88, CREAM)}
    if kind in big:
        return call(word, *big[kind], cut=kind not in ("name", "round", "ready"))
    if kind == "mode":
        return text(word, 58, 850, NAVY)
    if kind == "ink":
        return text(word, 34, 700, NAVY)
    if kind == "small":
        return text(word, 40, 800, CREAM, shade=NAVY)
    return text(word, 46, 800, (255, 255, 255))     # (a button's: tinted)


def sprites():
    out = {"White": Image.new("RGBA", (24, 24), (255, 255, 255, 255)), "Soft": soft()}
    out["Flower"], out["FlowerNone"], out["Tree"] = flower(64, edge=CREAM), empty(64), tree()
    out["Panel"] = panel()
    out["ButtonOn"], out["ButtonOff"] = button(CORAL, CORAL), button(CREAM, CREAM)
    out["ArrowBig"], out["Check"], out["Caution"] = arrow_big(), check(), caution()
    out["BeadNone"], out["BeadBlue"], out["BeadRed"] = bead(PALE, None), bead(BLUE, None), bead(RED, None)
    out["Lock"], out["Chevron"], out["Players1"], out["Players2"], out["PlayMarks"] = lock(), chevron(), players(1), players(2), play_marks()
    out["PictureGuard"], out["PictureCut"], out["Person"] = how("guard"), how("cut"), person()
    out["KeySides"], out["KeyUps"], out["KeyOk"] = remote("lr"), remote("ud"), remote("ok")
    for c in "0123456789":
        out["Digit" + c] = call(c, 100, cut=False)
    out["Glow"] = glow()
    out["Title"] = call("Dueli!", 236, bloom=True)
    for f in FACES:
        out["Face" + f.capitalize()] = portrait(f, 150)
    for f in FACES[2:]:
        out["Dark" + f.capitalize()] = silhouette(f, 110)
    for n in NAMES:
        out["Name" + n] = call(n, 88, cut=False)
    jobs = [(w, kind) for sq, en, kind in WORDS.values() for w in (sq, en)]
    with Pool(6) as pool:
        done = pool.starmap(paint, jobs, chunksize=4)
    for i, key in enumerate(WORDS):
        out[key + "Sq"], out[key + "En"] = done[2 * i], done[2 * i + 1]
    return out


def cards():
    """The menu's two pictures side by side, their corners round, a white edge, a plain foot for the word (taken in the game: BladePicturesTests.Cards)."""
    n = 512
    sheet = Image.new("RGBA", (n * 2, n), (0, 0, 0, 0))
    for i, name in enumerate(("duel", "cut")):
        path = os.path.join(PORTRAITS, f"card_{name}.png")
        shot = os.path.join(rh.REPO, "unity", "captures", "blade", f"card_{name}.png")
        if "--cards" in sys.argv:   # (taken anew by BladePicturesTests.Cards: its middle)
            Image.open(shot).convert("RGB").crop((420, 0, 1500, 1080)).resize((720, 720), Image.LANCZOS).save(path)
        pic = Image.open(path).convert("RGB").resize((n * 2, n * 2), Image.LANCZOS) if os.path.exists(path) else Image.new("RGB", (n * 2, n * 2), SKY)
        a = np.asarray(pic).astype(np.float32)
        y = np.linspace(0, 1, n * 2)[:, None, None]
        t = np.clip((y - 0.795) * n * 2, 0, 1)
        a = a * (1 - t) + np.array(CREAM, np.float32) * t
        big = Image.new("RGBA", (n * 2, n * 2), (0, 0, 0, 0))
        m = Image.new("L", big.size, 0)
        ImageDraw.Draw(m).rounded_rectangle((8, 8, n * 2 - 9, n * 2 - 9), radius=60, fill=255)
        big.paste(Image.new("RGB", big.size, WHITE), (0, 0), m)
        m = Image.new("L", big.size, 0)
        ImageDraw.Draw(m).rounded_rectangle((28, 28, n * 2 - 29, n * 2 - 29), radius=42, fill=255)
        big.paste(Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGB"), (0, 0), m)
        arr = np.asarray(big).astype(np.float32)
        al = arr[..., 3:] / 255
        pre = np.concatenate([arr[..., :3] * al, arr[..., 3:]], -1).reshape(n, 2, n, 2, 4).mean((1, 3))
        rgb = np.where(pre[..., 3:] > 0.5, pre[..., :3] / np.maximum(pre[..., 3:] / 255, 1e-3), 0)
        sheet.paste(Image.fromarray(np.concatenate([rgb, pre[..., 3:]], -1).clip(0, 255).astype(np.uint8), "RGBA"), (i * n, 0))
    bleed(sheet).save(os.path.join(BLADE, "Art", "blade_cards.png"))


def main():
    sp = sprites()
    sheet, at = Image.new("RGBA", (W, H), (0, 0, 0, 0)), {}
    gap, y, rows = 6, 0, []   # rows: [top, height, how far it's full]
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
    bleed(sheet).save(os.path.join(BLADE, "Art", "blade_ui.png"))
    cards()
    lines = ["// Written by tools/blade/hud.py: don't edit.", "using UnityEngine;", "", "namespace MoveIt.Games.Blade", "{",
             "    /// <summary>A picture on Dueli!'s sheet (blade_ui.png): its place there and its size on a 1080 screen.</summary>",
             "    public readonly struct BladePicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;",
             "        public BladePicture(int x, int y, int w, int h)", "        {",
             f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {H}f, w / {W}f, h / {H}f);", "            W = w;", "            H = h;", "        }", "    }", "",
             "    /// <summary>A word in both languages.</summary>", "    public readonly struct BladeWord", "    {", "        readonly BladePicture _sq, _en;",
             "        public BladeWord(BladePicture sq, BladePicture en) { _sq = sq; _en = en; }", "        public BladePicture Now => CommonStrings.Albanian ? _sq : _en;", "    }", "",
             "    public static class BladeSheet", "    {"]
    pic = lambda n: "new BladePicture({}, {}, {}, {})".format(*at[n])
    words = set()
    for key in WORDS:
        words |= {key + "Sq", key + "En"}
        lines.append(f"        public static readonly BladeWord {key} = new BladeWord({pic(key + 'Sq')}, {pic(key + 'En')});")
    for n in sorted(at):
        if n not in words:
            lines.append(f"        public static readonly BladePicture {n} = {pic(n)};")
    lines.append("        public static readonly BladePicture[] Digits = { " + ", ".join(f"Digit{i}" for i in range(10)) + " };")
    foes = [f.capitalize() for f in FACES[2:]]
    lines.append("        /// <summary>The ladder's, in order (BladeRoster).</summary>")
    lines.append("        public static readonly BladePicture[] Faces = { " + ", ".join("Face" + f for f in foes) + " };")
    lines.append("        public static readonly BladePicture[] Darks = { " + ", ".join("Dark" + f for f in foes) + " };")
    lines.append("        public static readonly BladePicture[] Names = { " + ", ".join("Name" + n for n in NAMES) + " };")
    lines.append("        public static readonly BladeWord[] Rounds = { Round1, Round2, Round3 };")
    lines += ["    }", "}", ""]
    open(os.path.join(BLADE, "Scripts", "BladeSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    if "--preview" in sys.argv:
        out = os.path.join(HERE, "out")
        os.makedirs(out, exist_ok=True)
        back = Image.new("RGBA", (W, y), (112, 168, 200, 255))
        back.alpha_composite(sheet.crop((0, 0, W, y)))
        back.convert("RGB").save(os.path.join(out, "sheet.png"))


if __name__ == "__main__":
    main()
