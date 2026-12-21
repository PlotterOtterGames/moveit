"""Boks!'s faces, painted as decals for the heads of art/ring/boxers.py (2026-12-17): a few bold shapes each, after the way
Wii Sports' are (big simple eyes, thick brows, one line of a mouth), our own people.

A tile covers 200 degrees round the head and its whole height: x = metres round the surface from the nose, y = metres over
the head's middle (HEAD_W, HEAD_LOW, HEAD_HIGH in step with art/ring/boxers.py). Colour over clear: the skin is the head's own.
Columns: looking, blinking, hurt, glad. Rows: the person, then the opponents as RingRoster has them.

python tools/ring/faces.py [--preview]   ->  Assets/Games/Ring/Art/ring_faces.png, ring_crowd.png
"""
import math, os, random, sys
from PIL import Image, ImageDraw

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Ring", "Art")
HEAD_W, HEAD_LOW, HEAD_HIGH = 0.195, -0.235, 0.225
ROUND = math.radians(200) * HEAD_W
TILE, SS = 256, 4
LOOK, BLINK, HURT, GLAD = range(4)


class Tile:
    def __init__(self, size=TILE, ink=(38, 26, 24)):
        self.n = size * SS
        self.im = Image.new("RGBA", (self.n, self.n), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)
        self.size, self.ink = size, ink

    def p(self, x, y):
        return ((x / ROUND + 0.5) * self.n, (1 - (y - HEAD_LOW) / (HEAD_HIGH - HEAD_LOW)) * self.n)

    def poly(self, pts, colour):
        self.d.polygon([self.p(*q) for q in pts], fill=tuple(colour) + (255,) if len(colour) == 3 else colour)

    def oval(self, x, y, rx, ry, colour, tilt=0.0, a0=0, a1=360):
        c, s = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
        pts = []
        for k in range(49):
            a = math.radians(a0 + (a1 - a0) * k / 48)
            u, v = rx * math.cos(a), ry * math.sin(a)
            pts.append((x + u * c - v * s, y + u * s + v * c))
        self.poly(pts, colour)

    def line(self, pts, width, colour=None, taper=0.0):
        """A brush stroke through points, round at its ends, thinner there by `taper`."""
        colour = colour or self.ink
        fine = []
        for i in range(len(pts) - 1):
            p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
            for k in range(14):
                t = k / 14
                fine.append(tuple(0.5 * (2 * p1[c] + (p2[c] - p0[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t * t +
                                         (3 * p1[c] - p0[c] - 3 * p2[c] + p3[c]) * t ** 3) for c in (0, 1)))
        fine.append(pts[-1])
        for i, (x, y) in enumerate(fine):
            u = i / (len(fine) - 1)
            w = width * (1 - taper * abs(2 * u - 1) ** 2) / 2
            self.oval(x, y, w, w, colour)

    def done(self):
        small = self.im.resize((self.size, self.size), Image.BOX)
        # the colour spreads under the clear parts: no dark seam round a shape when it's filtered
        px = small.load()
        flat = small.resize((1, 1), Image.BOX)
        base = Image.new("RGBA", small.size, self.ink + (0,))
        bp = base.load()
        for y in range(self.size):
            for x in range(self.size):
                r, g, b, a = px[x, y]
                if a:
                    k = 255 / a
                    bp[x, y] = (min(255, round(r * 1)), min(255, round(g * 1)), min(255, round(b * 1)), a) if a > 250 else \
                        (min(255, round(r)), min(255, round(g)), min(255, round(b)), a)
        return base


def lighter(c, k):
    return tuple(min(255, round(v + (255 - v) * k)) for v in c)


def face(who, look, size=TILE):
    f = dict(FACE)
    f.update(who)
    t = Tile(size, f["ink"])
    ex, ey, w, h = f["eye_x"], f["eye_y"], f["eye_w"], f["eye_h"]
    for s in (-1, 1):
        x = s * ex
        # the eye
        if look == LOOK:
            if f["white"]:
                t.oval(x, ey, w, h, (250, 250, 248))
                t.oval(x - s * w * 0.12, ey - h * 0.06, w * 0.62, h * 0.80, f["iris"])
                t.oval(x - s * w * 0.12, ey - h * 0.06, w * 0.34, h * 0.46, (16, 12, 14))
            else:
                t.oval(x, ey, w * 0.74, h, (22, 16, 18))
            t.oval(x - s * w * 0.12 + w * 0.20, ey + h * 0.34, w * 0.17, h * 0.2, (255, 255, 255))
            lid = f["lid"]  # how far the lid is down, and slanted in (a hard look)
            k = f["slant"]
            t.line([(x - s * w * 1.10, ey + h * (1 - lid) - h * k), (x, ey + h * (1.10 - lid)), (x + s * w * 1.14, ey + h * (0.62 - lid) + h * k * 0.5)], f["lash"], taper=0.35)
            if lid > 0.02:  # (what's over the lid's line is skin again)
                pass
            if f["lashes"]:
                for j in range(2):
                    a = x + s * w * (1.10 + 0.02 * j)
                    t.line([(a, ey + h * (0.62 - 0.45 * j)), (a + s * 0.015, ey + h * (0.80 - 0.45 * j))], f["lash"] * 0.8)
        elif look == BLINK:
            t.line([(x - s * w * 1.05, ey - h * 0.05), (x, ey - h * 0.34), (x + s * w * 1.05, ey - h * 0.05)], f["lash"] * 1.05, taper=0.3)
        elif look == HURT:  # squeezed shut: > <
            t.line([(x + s * w * 0.95, ey + h * 0.62), (x - s * w * 0.75, ey - h * 0.02)], f["lash"] * 1.25)
            t.line([(x - s * w * 0.75, ey - h * 0.02), (x + s * w * 0.95, ey - h * 0.62)], f["lash"] * 1.25)
        else:
            t.line([(x - s * w * 1.0, ey - h * 0.25), (x, ey + h * 0.42), (x + s * w * 1.0, ey - h * 0.25)], f["lash"] * 1.2, taper=0.3)
        # the brow
        by, tilt, bw, bl = f["brow_y"], f["brow_tilt"], f["brow"], f["brow_l"]
        if look == HURT:
            by, tilt = by - 0.004, -0.030
        elif look == GLAD:
            by, tilt = by + 0.018, -0.008
        x0, x1 = ex - bl * 0.52, ex + bl * 0.48
        t.line([(s * x0, by - tilt * 0.5), (s * (x0 + x1) / 2, by + tilt * 0.20 + 0.004), (s * x1, by + tilt * 0.5 - f["brow_drop"])], bw, f["brow_c"], taper=0.45)
    # cheeks
    if f["blush"]:
        for s in (-1, 1):
            for k in range(6):
                t2 = Image.new("RGBA", t.im.size, (0, 0, 0, 0))
                r = 1 - k / 6
                a, b = t.p(s * 0.118 - 0.034 * r, -0.062 + 0.024 * r), t.p(s * 0.118 + 0.034 * r, -0.062 - 0.024 * r)
                ImageDraw.Draw(t2).ellipse([a, b], fill=f["blush"] + (34,))
                t.im.alpha_composite(t2)
        t.d = ImageDraw.Draw(t.im)
    # moustache
    my, mw = f["mouth_y"], f["mouth_w"]
    if f["tache"]:
        c = f["brow_c"]
        for s in (-1, 1):
            t.line([(0, my + 0.030), (s * 0.038, my + 0.030), (s * 0.082, my + 0.004), (s * 0.104, my + 0.022)], f["tache"], c, taper=0.5)
            t.oval(s * 0.026, my + 0.027, 0.030, f["tache"] * 0.62, c)
    # mouth
    if look == LOOK or look == BLINK:
        b = f["mouth_bend"]
        t.line([(-mw, my + b), (0, my), (mw, my + b)], f["mouth_t"], f["mouth_c"], taper=0.25)
        if f["lips"]:
            t.oval(0, my - 0.006, mw * 0.72, 0.010, f["lips"])
            t.line([(-mw * 0.8, my + b * 0.8), (0, my - 0.001), (mw * 0.8, my + b * 0.8)], f["mouth_t"] * 0.6, f["mouth_c"], taper=0.3)
    elif look == HURT:
        t.oval(0, my - 0.012, mw * 0.80, 0.034, (70, 18, 24))
        t.oval(0, my - 0.028, mw * 0.46, 0.014, (214, 92, 92))
        t.oval(0, my + 0.014, mw * 0.56, 0.007, (250, 248, 244))
    else:
        t.oval(0, my + 0.014, mw * 1.2, 0.046, (70, 18, 24), a0=180, a1=360)
        t.oval(0, my + 0.0145, mw * 1.02, 0.013, (252, 250, 246), a0=180, a1=360)
    return t.done()


FACE = dict(ink=(38, 26, 24), iris=(84, 52, 34), white=True, eye_x=0.077, eye_y=0.016, eye_w=0.027, eye_h=0.035, lid=0.06, slant=0.05,
            lash=0.011, lashes=False, brow_y=0.076, brow_tilt=-0.010, brow=0.018, brow_l=0.082, brow_drop=0.004, brow_c=(38, 26, 24),
            blush=None, mouth_y=-0.122, mouth_w=0.040, mouth_bend=0.004, mouth_t=0.010, mouth_c=(92, 44, 40), lips=None, tache=0)

DARK, BROWN, FAIR, GREY, RED = (40, 28, 26), (92, 56, 34), (176, 122, 58), (150, 150, 156), (150, 62, 30)
# in step with art/ring/boxers.py LOOKS and RingLooks.cs
PEOPLE = [
    ("you", dict(brow_c=DARK, brow_tilt=0.004)),
    ("Arta", dict(brow_c=(128, 82, 40), iris=(70, 120, 62), eye_w=0.028, eye_h=0.038, lashes=True, brow=0.011, brow_tilt=-0.012, brow_y=0.082, blush=(240, 112, 104),
                  lips=(214, 86, 86), mouth_w=0.032, mouth_bend=0.010)),
    ("Dritan", dict(brow_c=BROWN, iris=(70, 92, 132), brow=0.022, brow_tilt=0.006, eye_h=0.030, lid=0.16, mouth_w=0.046, mouth_bend=-0.002)),
    ("Mira", dict(brow_c=DARK, iris=(60, 40, 30), eye_w=0.029, eye_h=0.034, lashes=True, brow=0.014, brow_tilt=0.012, brow_y=0.076, slant=0.10, lips=(176, 44, 66), mouth_w=0.034,
                  mouth_bend=0.004)),
    ("Genti", dict(brow_c=DARK, white=True, iris=(52, 34, 26), brow=0.024, brow_l=0.076, brow_y=0.084, brow_tilt=-0.006, eye_h=0.037, mouth_w=0.052, mouth_bend=0.012, mouth_t=0.012)),
    ("Lori", dict(brow_c=RED, iris=(64, 128, 112), brow=0.020, brow_tilt=0.030, brow_y=0.070, eye_h=0.031, slant=0.20, mouth_w=0.040, mouth_bend=0.006)),
    ("Kampioni", dict(brow_c=DARK, iris=(60, 40, 30), brow=0.028, brow_tilt=0.026, brow_y=0.068, eye_h=0.028, eye_y=0.014, lid=0.14, slant=0.16, mouth_w=0.036, mouth_bend=-0.006,
                      mouth_y=-0.132, tache=0.020)),
    ("Mbreti", dict(brow_c=GREY, iris=(66, 96, 120), brow=0.032, brow_tilt=0.034, brow_y=0.070, eye_h=0.027, eye_y=0.012, lid=0.18, slant=0.22, tache=0.030, mouth_w=0.030,
                    mouth_y=-0.138, mouth_bend=-0.004)),
]


def crowd(n=16, size=128):
    """Small faces for the people in the stands: the same strokes, mixed."""
    rnd = random.Random(7)
    out = []
    for k in range(n):
        girl = k % 2 == 1
        hair = rnd.choice([DARK, DARK, BROWN, FAIR, GREY if k > 11 else DARK])
        who = dict(brow_c=hair, iris=rnd.choice([(60, 40, 30), (70, 100, 130), (70, 110, 70)]), eye_x=rnd.uniform(0.066, 0.084), eye_y=rnd.uniform(0.0, 0.028), eye_w=rnd.uniform(0.026, 0.034),
                   eye_h=rnd.uniform(0.028, 0.042), white=rnd.random() < 0.6, lashes=girl, brow=0.012 if girl else rnd.uniform(0.018, 0.030), brow_tilt=rnd.uniform(-0.02, 0.02),
                   brow_y=rnd.uniform(0.074, 0.092), mouth_w=rnd.uniform(0.028, 0.052), mouth_bend=rnd.uniform(0.0, 0.016), mouth_t=0.013, lash=0.013,
                   lips=(206, 74, 84) if girl else None, blush=(240, 120, 110) if girl and k % 4 == 1 else None, tache=0.026 if k in (4, 10) else 0)
        out.append(face(who, GLAD if k in (2, 5, 8, 11, 14) else LOOK, size))
    return out


def main():
    os.makedirs(ART, exist_ok=True)
    sheet = Image.new("RGBA", (TILE * 4, TILE * len(PEOPLE)))
    for r, (_, who) in enumerate(PEOPLE):
        for c in range(4):
            sheet.paste(face(who, c), (c * TILE, r * TILE))
    sheet.save(os.path.join(ART, "ring_faces.png"))
    tiles = crowd()
    small = Image.new("RGBA", (512, 512))
    for k, im in enumerate(tiles):
        small.paste(im, (k % 4 * 128, k // 4 * 128))
    small.save(os.path.join(ART, "ring_crowd.png"))
    if "--preview" in sys.argv:
        out = os.path.join(os.path.dirname(__file__), "out")
        os.makedirs(out, exist_ok=True)
        for name, im in (("faces", sheet), ("crowd", small)):
            back = Image.new("RGBA", im.size, (214, 164, 130, 255))
            back.alpha_composite(im)
            back.convert("RGB").save(os.path.join(out, name + ".png"))


if __name__ == "__main__":
    main()
