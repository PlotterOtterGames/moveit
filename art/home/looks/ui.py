"""The flat pieces of the three home screens: every game's card picture out of its layers, small signs, words (Inter, as it comes with Blender), and what lies over the finished renders.
    python ui.py cards            the nine card pictures (parts/<game>_card.png, _deck.png with the playing card's corners) and what the renders need
    python ui.py over [row|house|hand]   the finished pictures -> unity/captures/home-looks/<n>_<idea>_{home,boot}.jpg"""
import importlib.util
import json
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(REPO, "unity", "captures", "home-looks")
PARTS = os.path.join(OUT, "parts")
GAMES = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games")
FREE, PASS = ["vrapo", "vishu", "pikturo", "iks", "boks", "tenis"], ["dueli", "volejboll", "lunapark"]
ALL = FREE + PASS
SUN, CORAL, SKY, GRAPE, LEAF, NIGHT, CREAM, INK, WHITE = (255, 201, 60), (255, 90, 78), (49, 198, 244), (123, 97, 255), (111, 214, 106), (20, 25, 56), (255, 247, 232), (50, 38, 70), (255, 255, 255)


def load(name, *path):
    s = importlib.util.spec_from_file_location(name, os.path.join(REPO, "tools", *path))
    m = importlib.util.module_from_spec(s)
    s.loader.exec_module(m)
    return m


bh, vh, logo = load("blade_hud", "blade", "hud.py"), load("vrapo_hud", "vrapo", "hud.py"), load("tundu_logo", "branding", "logo.py")


def word(t, size, weight=800, colour=WHITE, spacing=0):
    f = bh.font(size * 3, weight)
    l, a, r, b = f.getbbox(t)
    im = Image.new("RGBA", (int(r - l + 30 + spacing * 3 * len(t)), int(size * 3 * 1.5)), colour + (0,))
    d = ImageDraw.Draw(im)
    if spacing:
        x = 15
        for c in t:
            d.text((x, size * 0.6), c, font=f, fill=colour + (255,)); x += f.getlength(c) + spacing * 3
    else:
        d.text((15 - l, size * 0.6), t, font=f, fill=colour + (255,))
    im = im.resize((im.width // 3, im.height // 3), Image.LANCZOS)
    return im.crop(im.getbbox())


def shadow(im, blur=8, dy=5, a=0.45, colour=INK, grow=0):
    pad = blur * 3 + dy
    out = Image.new("RGBA", (im.width + 2 * pad, im.height + 2 * pad), colour + (0,))
    m = Image.new("L", out.size, 0)
    m.paste(im.getchannel("A"), (pad, pad + dy))
    if grow:
        m = m.filter(ImageFilter.MaxFilter(grow * 2 + 1))
    m = m.filter(ImageFilter.GaussianBlur(blur)).point(lambda v: int(v * a))
    out.putalpha(m)
    out.alpha_composite(im, (pad, pad))
    return out


def put(im, s, x, y, ax=0.5, ay=0.5):
    im.alpha_composite(s, (int(round(x - s.width * ax)), int(round(y - s.height * ay))))


def rounded(size, r, colour, a=255):
    im = Image.new("RGBA", (size[0] * 4, size[1] * 4), colour + (0,))
    ImageDraw.Draw(im).rounded_rectangle((0, 0, size[0] * 4 - 1, size[1] * 4 - 1), r * 4, fill=colour + (a,))
    return im.resize(size, Image.LANCZOS)


def sheet(game, sheet_png, rect):
    x, y, w, h = rect
    im = Image.open(os.path.join(GAMES, game, "Art", sheet_png)).convert("RGBA").crop((x, y, x + w, y + h))
    return im.crop(im.getbbox())


def name(game, height):
    """The game's own lettering."""
    if game == "vrapo":
        im = sheet("Runner", "vrapo_ui.png", (0, 0, 761, 292))
    elif game == "boks":
        im = sheet("Ring", "boks_ui.png", (0, 0, 780, 312))
    elif game == "volejboll":
        im = sheet("Volley", "volley_ui.png", (0, 306, 856, 204))
    return im.resize((int(im.width * height / im.height), int(height)), Image.LANCZOS)


# ---- small signs, drawn four times as big

class Sign:
    def __init__(self, n):
        self.n, self.im = n, Image.new("RGBA", (n * 4, n * 4), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def f(self, pts):
        k = self.n * 4 / 100
        return [(x * k, y * k) for x, y in pts]

    def shape(self, pts, c):
        self.d.polygon(self.f(pts), fill=c + (255,))
        return self

    def dot(self, x, y, r, c, ry=None):
        self.d.ellipse(self.f([(x - r, y - (ry or r)), (x + r, y + (ry or r))])[0] + self.f([(x - r, y - (ry or r)), (x + r, y + (ry or r))])[1], fill=c + (255,))
        return self

    def line(self, pts, w, c):
        p = self.f(pts)
        k = self.n * 4 / 100
        self.d.line(p, fill=c + (255,), width=int(w * k), joint="curve")
        for x, y in (p[0], p[-1]):
            self.d.ellipse((x - w * k / 2, y - w * k / 2, x + w * k / 2, y + w * k / 2), fill=c + (255,))
        return self

    def done(self):
        return self.im.resize((self.n, self.n), Image.LANCZOS)


def around(x, y, r, n=60, a0=0, a1=360, ry=None):
    return [(x + math.cos(math.radians(a0 + (a1 - a0) * i / n)) * r, y + math.sin(math.radians(a0 + (a1 - a0) * i / n)) * (ry or r)) for i in range(n + 1)]


def star(x, y, r, c, s, inner=0.52):
    return s.shape([(x + math.sin(math.pi * i / 5) * (r if i % 2 == 0 else r * inner), y - math.cos(math.pi * i / 5) * (r if i % 2 == 0 else r * inner)) for i in range(10)], c)


def sign(game, n):
    """One plain sign a game."""
    s = Sign(n)
    if game == "vrapo":
        s.shape([(50 + math.cos(a / 60 * math.tau) * 33 * (1 - 0.16 * max(0, -math.sin(a / 60 * math.tau))), 54 + math.sin(a / 60 * math.tau) * (44 if math.sin(a / 60 * math.tau) < 0 else 38)) for a in range(60)], (64, 178, 86))
        for x, y, r in ((40, 40, 8), (62, 58, 9), (38, 70, 6)):
            s.dot(x, y, r, CREAM)
    if game == "vishu":
        s.shape([(12, 34), (32, 52), (50, 20), (68, 52), (88, 34), (80, 80), (20, 80)], (238, 100, 150))
        for x, y in ((12, 31), (50, 17), (88, 31)):
            s.dot(x, y, 7, (238, 100, 150))
    if game == "pikturo":
        s.line([(74, 18), (52, 48)], 17, (60, 125, 210)); s.line([(50, 50), (44, 58)], 24, SUN)
        s.shape([(28, 52), (52, 70), (40, 84), (14, 92), (18, 72)], CORAL)
    if game == "iks":
        s.line([(20, 20), (80, 80)], 23, (232, 56, 46)); s.line([(80, 20), (20, 80)], 23, (232, 56, 46))
    if game == "boks":
        s.dot(55, 38, 31, (232, 56, 46), 30); s.shape([(34, 40), (84, 44), (78, 68), (36, 68)], (232, 56, 46)); s.dot(25, 46, 13, (232, 56, 46), 16); s.line([(28, 58), (40, 60)], 14, (232, 56, 46))
        s.d.rounded_rectangle([v for p in s.f([(33, 73), (81, 90)]) for v in p], s.n * 0.2, fill=(232, 56, 46, 255))
    if game == "tenis":
        s.dot(50, 50, 38, (178, 214, 44))
        s.line(around(4, 50, 34, a0=-52, a1=52), 6, CREAM); s.line(around(96, 50, 34, a0=128, a1=232), 6, CREAM)
    if game == "dueli":
        for i in range(5):
            a = i / 5 * math.tau - math.pi / 2
            s.dot(50 + math.cos(a) * 22, 50 + math.sin(a) * 22, 20, (240, 120, 160))
        s.dot(50, 50, 10, SUN)
    if game == "volejboll":
        s.dot(50, 50, 38, (42, 120, 214)); s.shape(around(50, 50, 38, a0=-60, a1=60) + around(26, 50, 34, a0=55, a1=-55), SUN); s.shape(around(50, 50, 38, a0=120, a1=240) + around(74, 50, 34, a0=235, a1=125), CREAM)
    if game == "lunapark":
        s.dot(50, 40, 30, CORAL, 33); s.shape([(50, 70), (42, 82), (58, 82)], CORAL); s.line([(50, 82), (46, 90), (53, 97)], 4, INK); s.dot(39, 29, 6, CREAM, 9)
    return s.done()


def lock(n, c=WHITE, hole=GRAPE):
    s = Sign(n)
    s.line(around(50, 38, 18, a0=180, a1=360), 10, c); s.line([(32, 38), (32, 50)], 10, c); s.line([(68, 38), (68, 50)], 10, c)
    s.d.rounded_rectangle([v for p in s.f([(20, 46), (80, 90)]) for v in p], s.n * 0.44, fill=c + (255,))
    s.dot(50, 65, 7, hole); s.line([(50, 66), (50, 75)], 6, hole)
    return s.done()


def gear(n, c=WHITE):
    s = Sign(n)
    for i in range(8):
        a = i / 8 * math.tau
        s.line([(50 + math.cos(a) * 24, 50 + math.sin(a) * 24), (50 + math.cos(a) * 37, 50 + math.sin(a) * 37)], 15, c)
    s.dot(50, 50, 29, c)
    m = Image.new("L", s.im.size, 0)
    k = s.n * 4 / 100
    ImageDraw.Draw(m).ellipse((37 * k, 37 * k, 63 * k, 63 * k), fill=255)
    s.im.putalpha(ImageChops.subtract(s.im.getchannel("A"), m))
    return s.done()


def people(n, count, c=WHITE):
    """How many play."""
    out = []
    for k in range(count):
        s = Sign(n)
        s.dot(50, 28, 17, c); s.shape(around(50, 88, 29, a0=180, a1=360, ry=38) + [(79, 90), (21, 90)], c)
        out.append(s.done())
    im = Image.new("RGBA", (n + int(n * 0.62) * (count - 1), n), (0, 0, 0, 0))
    for k, o in enumerate(out):
        im.alpha_composite(o, (int(n * 0.62) * k, 0))
    return im.crop(im.getbbox())


def figure(which, h):
    """The small white person of the games' screens (tools/vrapo/hud.py): Stand, Hands, Step ..."""
    im = vh.figures()[which]
    im = im.crop(im.getbbox())
    return im.resize((int(im.width * h / im.height), int(h)), Image.LANCZOS)


# ---- the card pictures

def card(game):
    W, H = 1400, 1700
    if game == "vishu":
        b = Image.open(os.path.join(GAMES, "Dress", "Art", "boutique.png")).convert("RGBA").crop((555, 0, 1365, 1080)).resize((900, 1200), Image.LANCZOS)
        s = Image.new("L", (900, 1200), 0)
        ImageDraw.Draw(s).ellipse((170, 1085, 770, 1165), fill=120)
        k = Image.new("RGBA", (900, 1200), (110, 50, 80, 0)); k.putalpha(s.filter(ImageFilter.GaussianBlur(22)))
        b.alpha_composite(k)
        return b
    b = Image.open(os.path.join(PARTS, game + "_bg.png")).convert("RGBA").resize((W, H), Image.LANCZOS)
    p = os.path.join(PARTS, game + "_shade.png")
    if os.path.exists(p):
        b.alpha_composite(Image.open(p).convert("RGBA").resize((W, H), Image.LANCZOS))
    return b.crop((250, 350, 1150, 1550))


def deck_face(game, c):
    """The same as a playing card: a cream face, its picture in it, its sign in two corners."""
    W, H, m = 900, 1200, 46
    im = Image.new("RGBA", (W, H), CREAM + (255,))
    inner = c.resize((W - 2 * m, H - 2 * m), Image.LANCZOS)
    a = rounded(inner.size, 44, WHITE).getchannel("A")
    d = ImageDraw.Draw(a)
    # its corners cut round for the signs
    for x, y in ((0, 0), (inner.width, inner.height)):
        d.ellipse((x - 150, y - 150, x + 150, y + 150), fill=0)
    im.paste(inner, (m, m), a)
    s = sign(game, 120)
    im.alpha_composite(s, (38, 38))
    im.alpha_composite(s.rotate(180), (W - 158, H - 158))
    return im


def back(n=900, h=1200):
    im = Image.new("RGBA", (n, h), (52, 60, 128, 255))
    els, box = logo.figure_only()
    small = logo.render(els, box, {"figure": "#4A56A6", "head": "#4A56A6"}, 92)
    for j in range(-1, 11):
        for i in range(-1, 8):
            im.alpha_composite(small.rotate(0), (max(0, min(n - small.width, int(i * 150 + (j % 2) * 75))), max(0, min(h - small.height, int(j * 128 + 12)))))
    d = rounded((430, 430), 215, NIGHT)
    im.alpha_composite(d, ((n - 430) // 2, (h - 430) // 2))
    big = logo.render(els, box, {"figure": "#FFC93C", "head": "#FF5A4E"}, 230)
    im.alpha_composite(big, ((n - big.width) // 2, (h - big.height) // 2))
    out = Image.new("RGBA", (n, h), CREAM + (255,))
    out.paste(im.crop((46, 46, n - 46, h - 46)), (46, 46), rounded((n - 92, h - 92), 44, WHITE).getchannel("A"))
    return out


def packet(w=980, h=1360):
    """What's printed on the foil packet."""
    im = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(im)
    for y in range(h):
        t = y / h
        d.line([(0, y), (w, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip((142, 118, 255), (92, 66, 222))) + (255,))
    for k in range(-2, 9):      # broad slanting stripes
        x = k * 190
        o = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ImageDraw.Draw(o).polygon([(x, 0), (x + 84, 0), (x + 84 - 520, h), (x - 520, h)], fill=(255, 255, 255, 20))
        im.alpha_composite(o)
    s = Sign(420)
    star(50, 52, 46, SUN, s, 0.56)
    im.alpha_composite(s.done(), ((w - 420) // 2, 350))
    els, box = logo.figure_only()
    k = logo.render(els, box, {"figure": "#5C42DE", "head": "#5C42DE"}, 150)
    im.alpha_composite(k, ((w - k.width) // 2, 505))
    a, b = word("Game", 132, 900), word("Pass", 132, 900)
    put(im, a, w / 2, 880); put(im, b, w / 2, 1022)
    return im


def cards():
    im = rounded((1050, 400), 80, GRAPE)
    im.alpha_composite(star(50, 52, 46, SUN, Sign(270), 0.56).done(), (120, 62))
    put(im, word("Game", 146, 900), 432, 122, 0); put(im, word("Pass", 146, 900), 432, 276, 0)
    im.save(os.path.join(PARTS, "sign.png"))
    packet().convert("RGB").save(os.path.join(PARTS, "packet.png"))
    for g in ALL:
        c = card(g)
        c.convert("RGB").save(os.path.join(PARTS, g + "_card.png"))
        deck_face(g, c).convert("RGB").save(os.path.join(PARTS, g + "_deck.png"))
        c.alpha_composite(Image.open(os.path.join(PARTS, g + "_fig.png")).convert("RGBA").resize((1400, 1700), Image.LANCZOS).crop((250, 350, 1150, 1550)))
        deck_face(g, c).convert("RGB").save(os.path.join(PARTS, g + "_full.png"))
    back().convert("RGB").save(os.path.join(PARTS, "back.png"))
    w = Image.open(os.path.join(PARTS, "vrapo_wide.png")).convert("RGB").resize((1920, 1080), Image.LANCZOS)
    w.filter(ImageFilter.GaussianBlur(3)).save(os.path.join(PARTS, "vrapo_soft.png"))
    print("cards", len(ALL))


# ---- what lies over the renders

def tundu(h, letters="#FFFFFF", figure="#FFC93C", head="#FF5A4E"):
    els, box = logo.wordmark()
    return logo.render(els, box, {"letters": letters, "figure": figure, "head": head}, h)


def play(h=84, colour=CREAM, ink=INK, count=1):
    """How one starts: hands up; and how many play."""
    w = word("Luaj", int(h * 0.44), 850, ink)
    f = figure("Hands", int(h * 1.20))
    n = people(int(h * 0.46), count, (150, 138, 168))
    im = Image.new("RGBA", (int(h * 1.12) + w.width + int(h * 0.80) + n.width, int(h * 1.34)), (0, 0, 0, 0))
    im.alpha_composite(rounded((im.width, h), h // 2, colour), (0, im.height - h))
    put(im, f, h * 0.60, im.height - h * 0.12, 0.5, 1.0)
    put(im, w, h * 1.12, im.height - h / 2, 0.0, 0.5)
    put(im, n, im.width - h * 0.38, im.height - h / 2, 1.0, 0.5)
    return im


def corner(im, x=1920 - 64, y=66, shade=INK):
    """Upper right: the camera sees somebody; the time; the settings."""
    g = shadow(gear(50), 5, 3, 0.4, shade)
    put(im, g, x, y, 1, 0.5)
    t = shadow(word("18:42", 36, 700), 5, 3, 0.4, shade)
    put(im, t, x - 70, y, 1, 0.5)
    f = shadow(figure("Stand", 66), 4, 2, 0.25, shade)
    put(im, f, x - 206, y, 1, 0.5)


def locked(d=62):
    im = rounded((d, d), d // 2, GRAPE)
    put(im, lock(int(d * 0.66)), d / 2, d / 2)
    ring = rounded((d + 8, d + 8), (d + 8) // 2, WHITE)
    ring.alpha_composite(im, (4, 4))
    return shadow(ring, 5, 3, 0.35)


def bloom(im, floor=205, r=(10, 34), k=(0.55, 0.45)):
    """Lamps glow a little into the air."""
    b = im.convert("RGB")
    m = b.convert("L").point(lambda v: max(0, v - floor) * 255 // (255 - floor))
    src = Image.composite(b, Image.new("RGB", b.size), m)
    for q, a in zip(r, k):
        b = ImageChops.add(b, src.filter(ImageFilter.GaussianBlur(q)).point(lambda v: int(v * a)))
    return b.convert("RGBA")


def load_render(n, glow=None):
    im = Image.open(os.path.join(PARTS, n + ".png")).convert("RGBA").resize((1920, 1080), Image.LANCZOS)
    spots = json.load(open(os.path.join(PARTS, n + ".json")))
    return im, {g: [(x * 1920, y * 1080) for x, y in q] for g, q in spots.items()}


def one():
    im, at = load_render("row")
    corner(im)
    put(im, shadow(tundu(52), 5, 3, 0.4), 60, 66, 0, 0.5)
    for g in PASS:
        x, y = at[g][0]
        if at[g][1][0] > 60:
            put(im, locked(58), max(x + 12, 44), y + 10)
    foot = at["vrapo"][2][1]
    put(im, shadow(name("vrapo", 206), 10, 8, 0.42), 960, foot + 6)
    put(im, shadow(play(74), 8, 5, 0.30), 960, foot + 162)
    return im


def two():
    im, at = load_render("house")
    m = Image.new("L", im.size, 0)
    ImageDraw.Draw(m).rectangle((600, 90, 1140, 262), fill=255)          # the name's neon alone
    im = Image.composite(bloom(im, 225, (7, 30), (0.16, 0.30)), im, m.filter(ImageFilter.GaussianBlur(30)))
    corner(im, 1920 - 54, 60)
    for g in PASS:
        put(im, locked(54), at[g][1][0] + 4, at[g][1][1] + 4)
    x = 216
    put(im, shadow(name("vrapo", 150), 10, 8, 0.42), x, 326)
    put(im, shadow(play(76), 8, 5, 0.30), x, 456)
    return im


def three():
    im, at = load_render("hand")
    corner(im)
    put(im, tundu(52, "#141938", "#FF5A4E", "#7B61FF"), 60, 66, 0, 0.5)
    x = 1400
    put(im, shadow(name("vrapo", 268), 12, 10, 0.34), x, 268)
    put(im, shadow(play(84), 8, 5, 0.25), x + 150, 474)
    return im


def boots(key):
    """Four moments, one after another."""
    W, H, g = 952, 535, 16
    im = Image.new("RGBA", (W * 2 + g, H * 2 + g), WHITE + (255,))
    for i in range(4):
        n = f"{key}boot{i + 1}" if i < 3 else None
        if n:
            q = Image.open(os.path.join(PARTS, n + ".png")).convert("RGBA").resize((1920, 1080), Image.LANCZOS)
            if n == "houseboot2":
                q = bloom(q, 215, (14, 46))
        else:
            q = {"row": one, "house": two, "hand": three}[key]()
        q = q.resize((W, H), Image.LANCZOS)
        d = rounded((52, 52), 26, NIGHT, 225)
        put(d, word(str(i + 1), 26, 850), 26, 26)
        q.alpha_composite(d, (18, H - 70))
        im.paste(q, ((i % 2) * (W + g), (i // 2) * (H + g)))
    return im


if __name__ == "__main__":
    if sys.argv[1] == "cards":
        cards()
    else:
        for k in sys.argv[2:] or ["row", "house", "hand"]:
            i = ["row", "house", "hand"].index(k) + 1
            {"row": one, "house": two, "hand": three}[k]().convert("RGB").save(os.path.join(OUT, f"{i}_{k}_home.jpg"), quality=94)
            boots(k).convert("RGB").save(os.path.join(OUT, f"{i}_{k}_boot.jpg"), quality=92)
            print(i, k)
