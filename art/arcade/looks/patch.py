"""Look 2, "the stalls": three of them, each done properly. Here the vegetable patch: moles steal what grows in it; two mallets are yours."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "zana"))
import bpy
import numpy as np
import lk
import fair
from lk import CORAL, CREAM, SKY, SUN, TAU, TEAL, Cage, Matrix, V, at, ease, grow, lathe, mix, ramp, rounded, smooth, spot, tone, vk
from shapes import Ball, blade, catmull, curve, limb, oval, petal, two

args, opt = lk.options()
lk.clear()
rnd = random.Random(8)
vk.COLOURS.update({"Folk Eye": "#231A2E", "Folk Glint": "#FFFFFF", "Folk Blush": "#FF8E8E", "Folk Line": "#3A2434", "Mouth": "#6B2A3C", "Tongue": "#FF7F8F", "Helmet": "#FFC93C", "Scarf": CORAL})
FUR, FUR_D, FUR_L, MUZZLE, PAW = "#94707A", "#5C3F58", "#C09AA2", "#F7DDC4", "#FFB3A6"
fur = lambda y0, y1: (lambda q, n, i, j: ramp([(0, FUR_D), (0.45, FUR), (1, FUR_L)], (q.y - y0) / (y1 - y0) * 0.75 + 0.16 * n.y + 0.10 + 0.05 * spot(q, 5.0, 2)))


# ------------------------------------------------------------------------------------------------ who lives under it

def mole(name, eyes="open", mouth="smile", hat=None, holds=None, paws="rim", glasses=False, look_=(0.0, 0.0)):
    """Sitting in his hole, 0.80 m of him to be seen; looks at the viewer. His feet are nobody's business."""
    p = Cage(name)
    lathe(p, [(0.20, -0.30), (0.315, -0.10), (0.340, 0.12), (0.325, 0.34), (0.295, 0.52), (0.285, 0.64), (0.262, 0.76), (0.200, 0.860), (0.105, 0.915), (0.0, 0.930)], n=20, squash=0.92, paint=fur(-0.05, 0.95))
    head = Ball((0, 0.60, 0.0), (0.292, 0.335, 0.270))
    # a lighter tummy
    tummy = Ball((0, 0.16, 0.045), (0.268, 0.30, 0.285))
    tummy.egg(p, "Painted", around=18, along=12, paint=lambda q, n, i, j: mix("#D9AE98", MUZZLE, ease(0.4 + q.y * 1.2)))
    for s in (-1, 1):
        p.egg((s * 0.250, 0.770, -0.02), (0.058, 0.062, 0.040), around=10, along=7, paint=lambda q, n, i, j: mix(FUR_D, PAW, 0.75) if n.z > 0.3 else vk.rgb(FUR))
    # the muzzle: broad, soft; the nose sits on its top
    muz = Ball((0, 0.545, 0.225), (0.168, 0.115, 0.135))
    muz.egg(p, "Painted", around=18, along=12, paint=lambda q, n, i, j: mix("#E9BFA6", MUZZLE, ease(0.5 + 0.6 * n.y)))
    p.egg((0, 0.625, 0.345), (0.066, 0.050, 0.050), around=12, along=9, mat="Nose")
    p.egg((-0.018, 0.650, 0.385), (0.016, 0.009, 0.008), around=8, along=5, mat="Folk Glint")
    ex, ey = 0.098, 0.735
    if eyes == "open":
        for s in (-1, 1):
            head.patch(p, oval(0.036, 0.050, 16), (s * ex + look_[0], ey - 0.60 + look_[1]), "Folk Eye", 0.002, 0.010)
            head.patch(p, oval(0.012, 0.015, 10), (s * ex + look_[0] - 0.010, ey - 0.60 + 0.018 + look_[1]), "Folk Glint", 0.013, 0.003)
            head.line(p, [(s * (ex + 0.045), 0.215), (s * ex, 0.232), (s * (ex - 0.045), 0.214)], 0.009, "Folk Line", lift=0.004)
    elif eyes == "sly":
        for s in (-1, 1):
            head.patch(p, [(x, min(y, 0.014)) for x, y in oval(0.040, 0.046, 20)], (s * ex + look_[0], ey - 0.60 + look_[1]), "Folk Eye", 0.002, 0.010)
            head.patch(p, oval(0.010, 0.010, 10), (s * ex + look_[0] - 0.012, ey - 0.60 + look_[1]), "Folk Glint", 0.013, 0.003)
            head.line(p, [(s * (ex + 0.052), 0.205), (s * ex, 0.180), (s * (ex - 0.050), 0.158)], 0.013, "Folk Line", lift=0.005)
    elif eyes == "tight":
        for s in (-1, 1):
            head.line(p, [(s * (ex + 0.050), 0.175), (s * (ex - 0.035), 0.135)], 0.011, "Folk Line", lift=0.006, ends=0.8)
            head.line(p, [(s * (ex + 0.050), 0.098), (s * (ex - 0.035), 0.135)], 0.011, "Folk Line", lift=0.006, ends=0.8)
    head.cheeks(p, 0.185, 0.045, 0.036, 0.024)
    if mouth == "smile":
        muz.line(p, [(-0.075, -0.012), (-0.038, -0.045), (0.0, -0.028), (0.038, -0.045), (0.075, -0.012)], 0.0075, "Folk Line", lift=0.003)
    if mouth in ("grin", "oh"):
        w, h = (0.082, 0.052) if mouth == "grin" else (0.044, 0.050)
        muz.patch(p, [(x, y if y < 0 or mouth == "oh" else y * 0.25) for x, y in oval(w, h, 24)], (0, -0.030), "Mouth", 0.003, 0.002)
        if mouth == "grin":
            muz.patch(p, [(x, y * 0.7) for x, y in oval(w * 0.5, h * 0.42, 16)], (0, -0.066), "Tongue", 0.005, 0.003)
    if mouth in ("smile", "grin"):
        for s in (-1, 1):
            q, n = muz.on(s * 0.0165, -0.052 if mouth == "smile" else -0.044, 0.006)
            rounded(p, tuple(q), (0.030, 0.040, 0.014), 0.007, "Tooth", tilt=14)

    def paw(at_, d, s, up=V((0, 1, 0))):
        """A digger's hand: a round palm, four fat fingers with pale nails."""
        a, d = V(at_), V(d).normalized()
        side = up.cross(d).normalized()
        nrm = d.cross(side).normalized()
        skin = lambda q, n, i, j: mix("#F08F8C", PAW, ease(0.5 + 0.6 * n.y))
        p.egg(tuple(a), (0.075, 0.045, 0.066), turn=Matrix((side, nrm, d)).transposed(), around=12, along=8, paint=skin)
        for k in range(4):
            f = -1.5 + k
            r = a + side * f * 0.036 + d * 0.045
            e = (d + side * f * 0.16 - nrm * 0.30).normalized()
            p.tube([tuple(r), tuple(r + e * 0.036), tuple(r + e * 0.068 - nrm * 0.010)], [0.022, 0.022, 0.016], around=8, paint=skin)
            p.tube([tuple(r + e * 0.060 - nrm * 0.004), tuple(r + e * 0.082 - nrm * 0.014), tuple(r + e * 0.102 - nrm * 0.028)], [0.014, 0.012, 0.004], "Tooth", around=6)
    arm = lambda q, n, i, j: ramp([(0, FUR_D), (0.5, FUR), (1, FUR_L)], 0.5 + 0.35 * n.y)
    if paws == "rim":
        for s in (-1, 1):
            p.tube([(s * 0.24, 0.42, 0.05), (s * 0.33, 0.26, 0.18), (s * 0.315, 0.155, 0.33)], [0.080, 0.072, 0.050], around=10, paint=arm)
            paw((s * 0.310, 0.130, 0.375), (s * 0.06, -0.30, 1), s)
    elif paws == "up":
        for s in (-1, 1):
            p.tube([(s * 0.23, 0.44, 0.02), (s * 0.40, 0.50, 0.10), (s * 0.44, 0.66, 0.16)], [0.080, 0.070, 0.050], around=10, paint=arm)
            paw((s * 0.445, 0.710, 0.18), (s * 0.05, 1, 0.15), s, up=V((0, 0, 1)))
    elif paws == "hold":
        for s in (-1, 1):
            p.tube([(s * 0.24, 0.42, 0.05), (s * 0.31, 0.28, 0.24), (s * 0.15, 0.26, 0.385)], [0.080, 0.070, 0.048], around=10, paint=arm)
            paw((s * 0.105, 0.265, 0.415), (-s * 1, 0.05, 0.35), s, up=V((0, 0.4, 1)))
    if hat == "straw":
        w = lambda q, n, i, j: mix("#C98A3C", "#FFDf8A".upper(), ease(0.45 + 0.5 * n.y + 0.08 * math.sin(math.hypot(q.x, q.z) * 95)))
        lathe(p, [(0.16, 0.860), (0.30, 0.845), (0.43, 0.815), (0.445, 0.822), (0.43, 0.838), (0.30, 0.872), (0.215, 0.885), (0.205, 0.96), (0.175, 1.035), (0.10, 1.065), (0.0, 1.07)], n=30, paint=w)
        lathe(p, [(0.219, 0.884), (0.226, 0.892), (0.217, 0.935), (0.205, 0.940)], n=30, mat="Scarf")
    if hat == "helmet":
        lathe(p, [(0.285, 0.825), (0.330, 0.818), (0.334, 0.834), (0.290, 0.850), (0.280, 0.905), (0.240, 1.005), (0.146, 1.070), (0.0, 1.095)], n=26, mat="Helmet", squash=0.95)
        p.tube([(0, 0.885, 0.23), (0, 0.890, 0.305)], [0.066, 0.062], "Steel", around=14)
        p.tube([(0, 0.890, 0.304), (0, 0.8905, 0.312)], [0.050, 0.046], "Tooth", around=14)
    if hat == "scarf":
        lathe(p, [(0.300, 0.40), (0.322, 0.395), (0.330, 0.43), (0.318, 0.475), (0.295, 0.47)], n=24, mat="Scarf", squash=0.94)
    if glasses:
        for s in (-1, 1):
            q, n = head.on(s * 0.100, 0.135, 0.040)
            ring = [tuple(V(q) + V((math.cos(TAU * k / 28) * 0.080, math.sin(TAU * k / 28) * 0.080, 0)) + V((0, 0, -abs(math.cos(TAU * k / 28) * 0.5 + s * 0.5) * 0.03))) for k in range(29)]
            p.tube(ring, 0.0105, "Folk Line", around=8, caps=False)
        q, _ = head.on(0, 0.150, 0.040)
        p.tube([tuple(V(q) + V((-0.026, 0, 0))), tuple(V(q) + V((0, 0.010, 0))), tuple(V(q) + V((0.026, 0, 0)))], 0.009, "Folk Line", around=7)
    return p.finish(2)


def carrot(name="Carrot"):
    p = Cage(name)
    prof = [(0.0, -0.36), (0.014, -0.33), (0.034, -0.22), (0.058, -0.06), (0.076, 0.07), (0.080, 0.13), (0.060, 0.170), (0.0, 0.178)]
    rows = [[(math.cos(TAU * j / 16) * r, y, math.sin(TAU * j / 16) * r) for j in range(16)] if r > 0.001 else [(0, y, 0)] for r, y in prof]
    p.rows(rows, paint=lambda q, n, i, j: mix("#E8642A", "#FF9F45", ease(0.4 + 0.5 * n.y + 0.8 * q.y)))
    for y, a in ((0.08, 0.3), (-0.02, 1.9), (-0.10, 0.9), (0.03, 3.4), (-0.17, 2.6)):      # (the little creases)
        r = curve([(0.0, 0.014), (0.25, 0.034), (0.55, 0.058), (0.9, 0.077), (1, 0.080)], (y + 0.33) / 0.46) + 0.0015
        p.tube([(math.cos(a + k) * r, y + 0.004 * math.sin(k * 6), math.sin(a + k) * r) for k in (0, 0.25, 0.5, 0.75, 1.0)], [0.001, 0.0035, 0.004, 0.0035, 0.001], around=5, paint=lambda *q: vk.rgb("#D4551F"))
    for k in range(7):
        a = TAU * k / 7
        d = V((math.cos(a), 0, math.sin(a)))
        L = 0.26 if k % 2 else 0.33
        petal(p, [tuple(d * 0.012 + V((0, 0.16, 0))), tuple(d * 0.030 + V((0, 0.16 + L * 0.45, 0))), tuple(d * 0.095 + V((0, 0.16 + L * 0.85, 0))), tuple(d * 0.150 + V((0, 0.16 + L * 0.93, 0)))], tuple(d + V((0, 0.4, 0))), 0.030, [(0, 0.25), (0.4, 0.6), (0.75, 1.0), (1, 0.15)], "Painted", two("#3E8E44", "#8FD45A"))
    return p.finish(1)


def radish(name="Radish"):
    p = Cage(name)
    lathe(p, [(0.0, -0.20), (0.008, -0.17), (0.022, -0.12), (0.085, -0.075), (0.122, 0.0), (0.108, 0.075), (0.050, 0.118), (0.0, 0.122)], n=16, paint=lambda q, n, i, j: mix("#FFF3EE", "#EE4C78", ease((q.y + 0.13) / 0.09)) if q.y < -0.03 else mix("#EE4C78", "#FF86A6", ease(0.3 + 0.7 * n.y)))
    for k in range(5):
        a = TAU * k / 5 + 0.3
        d = V((math.cos(a), 0, math.sin(a)))
        petal(p, [tuple(d * 0.01 + V((0, 0.11, 0))), tuple(d * 0.04 + V((0, 0.24, 0))), tuple(d * 0.12 + V((0, 0.36, 0))), tuple(d * 0.20 + V((0, 0.37, 0)))], tuple(d * 0.3 + V((0, 1, 0))), 0.062, [(0, 0.12), (0.3, 0.35), (0.7, 1.0), (1, 0.2)], "Painted", two("#4C9E4A", "#9ADB62", vein="#D8F0B0"))
    return p.finish(1)


def lettuce(name, a="#3F9A48", b="#C9F07E", seed=1):
    p = Cage(name)
    q = random.Random(seed)
    p.egg((0, 0.13, 0), (0.12, 0.13, 0.12), around=14, along=9, paint=lambda c, n, i, j: mix(a, b, 0.6 + 0.3 * n.y))
    for ring, (n, out, up, w) in enumerate(((5, 0.12, 0.27, 0.13), (7, 0.22, 0.20, 0.15), (8, 0.30, 0.10, 0.16))):
        for k in range(n):
            t = TAU * (k + 0.5 * ring + q.uniform(-0.1, 0.1)) / n
            d = V((math.cos(t), 0, math.sin(t)))
            petal(p, [tuple(d * 0.03 + V((0, 0.02, 0))), tuple(d * out * 0.6 + V((0, up * 0.55, 0))), tuple(d * out + V((0, up, 0))), tuple(d * (out + 0.05) + V((0, up - 0.02, 0)))], tuple(-d * 0.5 + V((0, 1, 0))), w, [(0, 0.30), (0.4, 0.85), (0.8, 1.0), (1, 0.55)], "Painted", two(a, b, edge=mix(b, "#FFFFFF", 0.25) and "#E4FBA4"), cup=0.5)
    return p.finish(1)


def hill(name, seed):
    """Thrown up earth round a hole."""
    p = Cage(name)
    n = 30
    rows = []
    for r, y in ((0.62, -0.08), (0.58, 0.02), (0.50, 0.085), (0.43, 0.125), (0.385, 0.125), (0.355, 0.06), (0.345, -0.10), (0.34, -0.34), (0.0, -0.36)):
        row = []
        for j in range(n if r > 0 else 1):
            a = TAU * j / n
            k = 1 + (0.075 * spot((math.cos(a) * 1.6, r, math.sin(a) * 1.6), 1.7, seed) if r > 0.36 else 0)
            row.append((math.cos(a) * r * k, y + (0.05 * spot((math.cos(a) * 2, r * 3, math.sin(a) * 2), 1.4, seed + 4) if 0.36 < r < 0.60 else 0), math.sin(a) * r * k))
        rows.append(row)
    p.rows(rows, paint=lambda q, nn, i, j: mix("#3A2230", ramp([(0, "#7A4A3A"), (0.6, "#A8694A"), (1, "#C98A5E")], 0.45 + 0.4 * nn.y + 0.25 * spot(q, 6, seed)), 1 if i < 4 else max(0.0, 0.75 - 0.35 * (i - 4))))
    r = random.Random(seed)
    for k in range(16):      # clods
        a, f, s = r.uniform(0, TAU), r.uniform(0.46, 0.70), r.uniform(0.022, 0.055)
        p.egg((math.cos(a) * f, 0.105 * ease((0.62 - f) / 0.14) + s * 0.3, math.sin(a) * f), (s, s * 0.8, s), around=8, along=6, paint=lambda q, nn, i, j: mix("#7E4C3B", "#C2835A", 0.5 + 0.5 * nn.y))
    return p.finish(1)


# ------------------------------------------------------------------------------------------------ your mallet

def mallet(name, colour):
    """Its handle runs along +y, its head lies across (x) at y 0.95; the origin is where one holds it."""
    p = Cage(name)
    p.tube([(0, -0.16, 0), (0, -0.15, 0), (0, 0.4, 0), (0, 0.90, 0)], [0.030, 0.040, 0.034, 0.036], around=12, paint=lambda q, n, i, j: mix("#A8683C", "#E3AC70", 0.5 + 0.4 * n.z + 0.2 * spot(V((q.x * 4, q.y * 0.6, q.z * 4)), 3, 2)))
    c1, c2 = mix(colour, "#5B2060", 0.20), mix(colour, "#FFFFFF", 0.12)
    prof = [(-0.300, 0.0), (-0.298, 0.110), (-0.275, 0.168), (-0.235, 0.190), (-0.190, 0.196), (-0.183, 0.178), (-0.172, 0.172), (0.172, 0.172), (0.183, 0.178), (0.190, 0.196), (0.235, 0.190), (0.275, 0.168), (0.298, 0.110), (0.300, 0.0)]
    n = 28
    rows = [[(x, 0.95 + math.cos(TAU * j / n) * r, math.sin(TAU * j / n) * r) for j in range(n)] if r > 0 else [(x, 0.95, 0)] for x, r in prof]
    p.rows(rows, paint=lambda q, nn, i, j: mix(c1, c2, ease(0.45 + 0.5 * nn.y)) if 0.176 < abs(q.x) else mix("#DCC7B8", CREAM, ease(0.5 + 0.5 * nn.y)))
    return p.finish(1)


def hold(o, grip, head, face):
    """The mallet from a grip to where its head's middle is, its striking face looking along `face`."""
    g, h = V(grip), V(head)
    y = (h - g).normalized()
    x = V(face)
    x = (x - y * x.dot(y)).normalized()
    m = Matrix((x, y, x.cross(y))).transposed().to_4x4()      # (Unity's x, y, z as Blender sees them: the cage was turned by U, so turn it back first)
    un = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0))).to_4x4()
    o.matrix_world = Matrix.Translation(h - y * 0.95) @ m @ un


# ------------------------------------------------------------------------------------------------ the patch

BED, FRONT, BACK_, WIDE = 0.62, -0.55, 1.55, 3.25       # its top, from y to y, half its width
HOLES = [(-2.12, 0.42), (-1.06, 0.30), (0.0, 0.26), (1.06, 0.30), (2.12, 0.42)]


def bed():
    p = Cage("Bed")
    board = lambda k: (lambda q, n, i, j: ramp([(0, "#9A5F3C"), (0.5, "#CC8E58"), (1, "#EDBB82")], 0.42 + 0.10 * k + 0.30 * n.y + 0.16 * spot(V((q.x * 0.6, q.y * 9, q.z * 5)), 1.0, k * 3)))
    for k, z in enumerate((0.12, 0.36, 0.60)):
        rounded(p, (0, z, -FRONT + 0.05), (2 * WIDE + 0.22, 0.232, 0.10), 0.028, paint=board(k % 3 * 0.8))
        for s in (-1, 1):
            rounded(p, (s * (WIDE + 0.05), z, -(FRONT + BACK_) / 2), (0.10, 0.232, BACK_ - FRONT + 0.1), 0.028, paint=board(k * 0.7))
        rounded(p, (0, z, -BACK_ - 0.05), (2 * WIDE + 0.22, 0.232, 0.10), 0.028, paint=board(k * 0.5))
    for x in (-WIDE - 0.02, -WIDE / 3, WIDE / 3, WIDE + 0.02):
        rounded(p, (x, 0.34, -FRONT + 0.125), (0.13, 0.82, 0.075), 0.030, paint=board(1.6))
    p.finish(0)
    x, y = np.meshgrid(np.linspace(-WIDE, WIDE, 420), np.linspace(FRONT, BACK_, 150))
    z = BED + 0.020 * lk.cloudy(x * 3.0, y * 3.0, 4) + 0.010 * lk.cloudy(x * 9, y * 9, 5) - 0.02
    for hx, hy in HOLES:
        z -= 0.6 * (np.hypot(x - hx, y - hy) < 0.40)
    a = 0.5 + 0.5 * lk.cloudy(x * 2.2, y * 2.6, 9) + 0.15 * lk.cloudy(x * 12, y * 12, 1)
    c = np.stack([np.interp(a, [0, 0.5, 1], [vk.rgb(q)[i] for q in ("#7A4838", "#9C5F45", "#BC7D55")]) for i in range(3)], -1)
    lk.sheet("Soil", x, y, z, c)
    for i, (hx, hy) in enumerate(HOLES):
        at(hill("Hill %d" % i, i * 5 + 2), hx, hy, BED - 0.03, 0, (0.98, 0.98, 0.95))


bed()
sit = lambda o, i, up=0.0, turn=0.0, size=1.0, **k: at(o, HOLES[i][0], HOLES[i][1], BED + up, turn, size, **k)

# the first has his carrot and is pleased with himself
sit(mole("Mole A", "sly", "grin", hat="straw", paws="hold", look_=(0.012, 0)), 0, 0.10, 14)
c = carrot()
at(c, HOLES[0][0] + 0.16, HOLES[0][1] - 0.47, BED + 0.40, 0, 1.0, lean=-62)
# the second has just been hit
o = mole("Mole B", "tight", "oh", hat="scarf", paws="rim")
sit(o, 1, 0.02, 2, (1.22, 1.16, 0.60))
c2 = carrot("Carrot flies")
at(c2, HOLES[1][0] - 0.52, 0.10, BED + 1.30, 20, 1.05, lean=-128)
# the third only looks out
sit(mole("Mole C", "open", "smile", hat="helmet", paws="rim", look_=(-0.018, 0.004)), 2, -0.36, -2)
# the fifth sees what is coming
sit(mole("Mole D", "open", "oh", paws="up", glasses=True, look_=(-0.012, 0.018)), 4, 0.10, -14)
q = radish()
at(q, HOLES[4][0] - 0.44, HOLES[4][1] - 0.52, BED + 0.20, 0, 1.15, lean=70)
# the fourth is no mole: leave him alone
h = lk.lib("Hedgehog", "zana/folk.blend")
print("NOTE hedgehog", [round(v, 2) for v in h.dimensions])
lk.twin(h, HOLES[3][0], HOLES[3][1], BED - 0.02, 8, 0.62 / max(h.dimensions.x, 0.01))

# what grows here
greens = [lettuce("Lettuce %d" % i, *c, seed=i) for i, c in enumerate((("#3F9A48", "#C9F07E"), ("#2F8A5A", "#A8E58A"), ("#8A3B6B", "#D98AAE")))]
for o in greens:
    o.location = (0, 0, -300)
k = 0
for x in np.arange(-2.95, 3.0, 0.62):
    lk.twin(greens[k % 2 if k % 5 else 2], x + rnd.uniform(-0.04, 0.04), 1.13 + rnd.uniform(-0.04, 0.04), BED, rnd.uniform(0, 360), rnd.uniform(0.95, 1.15))
    k += 1
tops = carrot("Carrot in the ground")
tops.location = (0, 0, -300)
for i, x in enumerate((-1.60, -0.53, 0.53, 1.60)):
    lk.twin(tops, x, 0.78, BED - 0.075, i * 70, 1.0)
for i, x in enumerate((-1.62, 0.52, 1.60)):
    lk.twin(tops, x, -0.22, BED - 0.10, i * 50 + 20, 0.95)

left, right = mallet("Mallet L", CORAL), mallet("Mallet R", "#3E9CEB")
hold(left, (-1.52, -0.62, 1.36), (HOLES[1][0] + 0.02, HOLES[1][1] - 0.02, BED + 0.90), (0.10, 0.12, -1))
hold(right, (1.50, -1.75, 1.06), (1.06, -0.80, 1.70), (-0.80, 0.50, -0.30))


import meadow  # noqa: E402
meadow.make(rnd)
lk.world([(0.0, "#F3FAF6"), (0.10, "#C9ECF8"), (0.32, "#79C8F4"), (0.75, "#3C97E4")], 0.95)
lk.sun((-0.50, -0.55, 0.70), 4.0, "#FFE6BE", 1.5)
lk.haze("#CDEAF4", 14, 160, 0.55)
lk.lamp("Fill", (2.5, -5.0, 3.4), 3.0, 60, "#FFF2E4", (0, 0.4, 0.9))
lk.camera((0, -3.95, 2.32), (0, 0.85, 1.46), 43)
lk.shoot(args[0], opt("--samples", 48), opt("--part", 0.5), exposure=0.05)
