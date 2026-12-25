"""Everything of the ride that is a model of its own: made once by these functions into ride.blend, from then on the .blend is the original (README.md).
Each stands on the ground (or hangs where it hangs) at its own origin; z is the way the ride goes, riders come from behind (-z)."""
import math
import random

import bpy

import kit
import vk
from kit import CORAL, CREAM, SKY, SUN, TAU, TEAL, V, Cage, Matrix, ease, lathe, mix, rgb, rounded, tone, white

COLOURS = (CORAL, SUN, TEAL, SKY)


# ------------------------------------------------------------------------------------------------ the ride's own

def car():
    """A round toy tub for two on four wheels, low at the sides, its nose and its back round and high."""
    p = Cage("Car")
    n, W, D = 44, 1.36, 1.14

    def ring(k, y, top=False, lift=0.0):
        out = []
        for j in range(n):
            a = TAU * (j + 0.5) / n
            c, s = math.cos(a), math.sin(a)
            e = 2 / 3.4
            x, z = math.copysign(abs(c) ** e, c) * W * k, math.copysign(abs(s) ** e, s) * D * k
            h = y
            if top:
                f = z / D
                h = y + 0.12 * ease((f - 0.35) / 0.60) + 0.17 * ease((-f - 0.25) / 0.62)
            out.append((x, h + lift, z))
        return out
    lo, hi = mix("#3E9CEB", "#3B2A7A", 0.28), mix("#3E9CEB", "#FFFFFF", 0.10)
    floor = mix("#3E9CEB", "#3B2A7A", 0.42)
    # (the floor: the shade of the two who stand on it)
    shade = lambda q: max(1 - ease((math.hypot(q.x - x, q.z - kit.BACK) - 0.05) / 0.36) for x in (-kit.SEAT, kit.SEAT))
    paint = lambda q, nn, i, j: mix(floor, "#1E1450", 0.66 * shade(q)) if i >= 12 else floor if i == 11 else mix(lo, hi, ease(0.20 + 0.75 * q.y / 1.1 + 0.15 * nn.y)) if i not in (4, 5) else mix("#E9DCCB", CREAM, 0.6 + 0.4 * nn.y)
    p.rows([ring(0.50, 0.06), ring(0.80, 0.08), ring(0.94, 0.16), ring(0.985, 0.275), ring(1.0, 0.282), ring(1.012, 0.375), ring(1.012, 0.382), ring(1.02, 0.56, True), ring(1.02, 0.76, True), ring(0.99, 0.805, True), ring(0.945, 0.765, True),
            ring(0.92, 0.58, True), ring(0.90, 0.285), ring(0.78, 0.28), ring(0.66, 0.28), ring(0.54, 0.28), ring(0.42, 0.28), ring(0.30, 0.28), ring(0.12, 0.28)], paint=paint)
    # a star on its nose and one on its back
    for z, s in ((D * 1.02, 1), (-D * 1.02, -1)):
        r = [(math.sin(TAU * k / 10) * (0.16 if k % 2 == 0 else 0.075) * s, 0.0 + math.cos(TAU * k / 10) * (0.16 if k % 2 == 0 else 0.075)) for k in range(10)]
        y0 = 0.66
        p.rows([[(x, y0 + y, z - 0.03 * s) for x, y in r], [(x, y0 + y, z + 0.030 * s) for x, y in r], [(0, y0, z + 0.055 * s)]], "Sun")
    for x in (-0.62, 0.62):
        for z in (-0.68, 0.68):
            q = [[(x + s * 0.09, 0.075 + math.cos(TAU * k / 18) * r, z + math.sin(TAU * k / 18) * r) for k in range(18)] for s, r in ((-1, 0.08), (-1, 0.13), (-0.7, 0.15), (0.7, 0.15), (1, 0.13), (1, 0.08))]
            p.rows(q, "Rubber")
    rounded(p, (0, 0.05, 0), (1.15, 0.10, 1.6), 0.04, "Plum")
    # a bar to hold on to before each of the two
    for x in (-kit.SEAT, kit.SEAT):
        z = kit.BACK
        p.tube([(x - 0.33, 0.27, z + 0.46), (x - 0.33, 0.62, z + 0.44), (x - 0.30, 0.90, z + 0.36), (x, 0.95, z + 0.33), (x + 0.30, 0.90, z + 0.36), (x + 0.33, 0.62, z + 0.44), (x + 0.33, 0.27, z + 0.46)], 0.042, around=9, paint=white)
    # a soft board over the wheels in front
    rounded(p, (0, 0.52, 0.66), (2.02, 0.42, 0.46), 0.14, paint=lambda q, nn, i, j: mix(lo, hi, ease(0.10 + 0.8 * nn.y)))
    return p.finish(1)


def balloon():
    """White: the game gives it its colour. Its middle at the origin, 0.62 m tall."""
    p = Cage("Balloon")
    prof = [(0.040, -0.012), (0.030, 0.020), (0.022, 0.040), (0.12, 0.12), (0.40, 0.40), (0.72, 0.78), (0.93, 1.20), (1.0, 1.56), (0.94, 1.92), (0.72, 2.22), (0.38, 2.40), (0.0, 2.46)]
    s = 0.255
    lathe(p, [(r * s, (y - 1.40) * s) for r, y in prof], n=18, paint=lambda q, n, i, j: mix("#B9A6D6", "#FFFFFF", ease(0.42 + 1.1 * q.y + 0.30 * n.y)))
    p.tube([(0, -0.355, 0), (0.035, -0.62, 0.01), (-0.03, -0.92, 0), (0.02, -1.22, 0)], 0.009, around=4, paint=lambda q, n, i, j: rgb('#FFFFFF'))
    return p.finish(0)


def big_balloon():
    """The one that takes two hands: twice as big, in stripes."""
    p = Cage("BigBalloon")
    prof = [(0.040, -0.012), (0.030, 0.020), (0.022, 0.040), (0.12, 0.12), (0.40, 0.40), (0.72, 0.78), (0.93, 1.20), (1.0, 1.56), (0.94, 1.92), (0.72, 2.22), (0.38, 2.40), (0.0, 2.46)]
    s = 0.50
    lathe(p, [(r * s, (y - 1.40) * s) for r, y in prof], n=24, paint=lambda q, n, i, j: mix(mix(SUN if (j // 3) % 2 else CORAL, "#5A2F7E", 0.20), mix(SUN if (j // 3) % 2 else CORAL, "#FFFFFF", 0.14), ease(0.40 + 0.6 * q.y + 0.30 * n.y)))
    return p.finish(0)


def beam():
    """What one ducks under: a thick padded bar in red and white (its middle at the origin, it swings when it is hit)."""
    p = Cage("Beam")
    n = 9
    for k in range(n):
        x0, x1 = -2.05 + 4.1 * k / n, -2.05 + 4.1 * (k + 1) / n
        c = CORAL if k % 2 == 0 else CREAM
        p.tube([(x0 + 0.002, 0, 0), (x0 + 0.05, 0, 0), ((x0 + x1) / 2, 0, 0), (x1 - 0.05, 0, 0), (x1 - 0.002, 0, 0)], [0.155, 0.172, 0.178, 0.172, 0.155], around=14, paint=lambda q, nn, i, j, c=c: mix(mix(c, "#5A2A6B", 0.24), mix(c, "#FFFFFF", 0.10), ease(0.5 + 0.5 * nn.y)))
    for s in (-1, 1):
        p.egg((s * 2.10, 0, 0), (0.20, 0.20, 0.20), "Sun", around=12, along=8)
    return p.finish(0)


def frame(name, high, wide):
    """Two white posts beside the ride, their feet on its ties, a ball on top."""
    p = Cage(name)
    for s in (-1, 1):
        p.tube([(s * 0.55, -0.40, 0), (s * (wide - 0.35), -0.42, 0), (s * wide, -0.10, 0), (s * wide, 0.5, 0), (s * wide, high, 0)], 0.088, around=10, paint=white)
        p.egg((s * wide, high + 0.10, 0), (0.17, 0.17, 0.17), "Sun", around=12, along=8)
    return p.finish(0)


# ------------------------------------------------------------------------------------------------ the fair

def wheel_rim(R=10.5):
    """What turns of the big wheel (round z)."""
    p = Cage("WheelRim")
    ring = lambda r, o, k=60: [(math.cos(TAU * i / k) * r, math.sin(TAU * i / k) * r, o) for i in range(k + 1)]
    for o in (-0.75, 0.75):
        p.tube(ring(R, o), 0.17, around=7, paint=white, caps=False)
        p.tube(ring(R * 0.80, o, 48), 0.10, around=6, paint=white, caps=False)
        for i in range(12):
            a = TAU * i / 12
            p.tube([(0, 0, o * 0.7), (math.cos(a) * R, math.sin(a) * R, o)], 0.085, around=6, paint=white)
            b = TAU * (i + 0.5) / 12
            p.tube([(math.cos(a) * R * 0.8, math.sin(a) * R * 0.8, o), (math.cos(b) * R, math.sin(b) * R, o)], 0.055, around=5, paint=white)
            p.tube([(math.cos(b) * R, math.sin(b) * R, o), (math.cos(a + TAU / 12) * R * 0.8, math.sin(a + TAU / 12) * R * 0.8, o)], 0.055, around=5, paint=white)
    red = lambda q, n, i, j: mix("#C2434F", CORAL, ease(0.4 + 0.6 * n.y))
    p.rows([[(math.cos(TAU * j / 20) * r, math.sin(TAU * j / 20) * r, o) for j in range(20)] for o, r in ((-1.35, 0.3), (-1.3, 0.75), (1.3, 0.75), (1.35, 0.3))], paint=red)
    return p.finish(0)


def wheel_legs(R=10.5, high=13.1):
    p = Cage("WheelLegs")
    red = lambda q, n, i, j: mix("#C2434F", CORAL, ease(0.4 + 0.6 * n.y))
    for o in (-1.55, 1.55):
        for sx in (-1, 1):
            p.tube([(0, high + 0.2, o), (sx * R * 0.46, -0.8, o * 2.0)], 0.27, around=9, paint=red)
        p.tube([(-R * 0.23, high - R * 0.58, o * 1.45), (R * 0.23, high - R * 0.58, o * 1.45)], 0.16, around=8, paint=red)
    return p.finish(0)


def cabin(name, c):
    """Hangs from its origin."""
    q = Cage(name)
    lathe(q, [(0.25, -1.75), (0.72, -1.68), (0.92, -1.30), (0.95, -0.92), (0.86, -0.90), (0.80, -1.2), (0.2, -1.25)], n=16, paint=tone(c, 0.2, -1.75, -0.9))
    lathe(q, [(1.16, 0.02), (1.20, -0.06), (1.08, 0.10), (0.62, 0.42), (0.10, 0.56), (0.0, 0.58)], n=16, paint=tone(c, 0.14, 0, 0.55))
    for k in range(4):
        a = TAU * (k + 0.5) / 4
        q.tube([(math.cos(a) * 0.86, -1.0, math.sin(a) * 0.86), (math.cos(a) * 0.86, 0.08, math.sin(a) * 0.86)], 0.045, "Cream", around=5)
    return q.finish(1)


def carousel_top():
    """What turns of the carousel: its floor, the middle, the striped roof (the horses are their own)."""
    p = Cage("CarouselTop")
    lathe(p, [(5.2, 0.32), (5.25, 0.46), (0.0, 0.48)], n=40, cap0=False, paint=lambda q, n, i, j: mix("#F3DFC0", "#FFF3D9", ease(n.y)))
    lathe(p, [(1.35, 0.44), (1.35, 4.4)], n=20, paint=tone(CREAM, 0.12, 0, 4), cap0=False, cap1=False)
    n, seg = 16, 3
    y0, y1, r0 = 4.35, 7.2, 5.9
    for k in range(n):
        c = CORAL if k % 2 == 0 else CREAM
        rows = []
        for r, h, sc in ((0.25, y1, 0), (r0 * 0.40, y1 - (y1 - y0) * 0.42, 0), (r0 * 0.72, y1 - (y1 - y0) * 0.70, 0), (r0, y0, 0), (r0 * 1.005, y0 - 0.55, 1)):
            rows.append([(math.cos(TAU * (k + j / seg) / n) * r, h - (0.22 * math.sin(math.pi * j / seg) if sc else 0), math.sin(TAU * (k + j / seg) / n) * r) for j in range(seg + 1)])
        p.rows(rows, around=False, cap0=False, cap1=False, out=lambda m: m - vk.U((0, 2.0, 0)), paint=lambda q, nn, i, j, c=c: mix(mix(c, "#6B3A7A", 0.14), mix(c, "#FFFFFF", 0.10), ease((q.y - y0 + 0.5) / 2.5)))
    # its inner side
    lathe(p, [(r0 * 0.99, y0 - 0.50), (r0 * 0.98, y0 + 0.02), (1.3, y0 + 0.35)], n=32, cap0=False, cap1=False, out=lambda m: vk.U((0, 0, 0)) - m + vk.U((0, 3.0, 0)), paint=lambda q, nn, i, j: rgb("#E8B7A0"))
    lathe(p, [(0.26, 7.1), (0.30, 7.4), (0.0, 7.75)], "Sun", n=12, cap0=False)
    return p.finish(0)


def carousel_foot():
    p = Cage("CarouselFoot")
    lathe(p, [(5.4, -0.8), (5.5, 0.26), (5.35, 0.36), (4.9, 0.37)], n=40, cap0=False, cap1=False, paint=lambda q, n, i, j: rgb(CORAL) if i < 2 else rgb(CREAM))
    return p.finish(0)


def horse(name, c, mane):
    """A plain little horse on its pole; it runs along +x."""
    q = Cage(name)
    R = lambda pts: [(z, y, -x) for x, y, z in pts]
    paint = lambda a, nn, i, j: mix(mix(c, "#6B4A80", 0.22), c, ease(0.45 + 0.5 * nn.y))
    own = lambda *a: rgb(mane)
    q.egg((0, 1.55, 0), (0.72, 0.36, 0.34), around=12, along=8, paint=paint)
    q.tube(R([(0, 1.65, 0.42), (0, 2.05, 0.72), (0, 2.42, 0.86)]), [0.27, 0.20, 0.17], around=9, paint=paint)
    q.egg((1.02, 2.42, 0), (0.33, 0.17, 0.16), turn=Matrix.Rotation(-0.45, 3, "Z"), around=9, along=6, paint=paint)
    q.tube(R([(0, 2.72, 0.80), (0, 2.45, 0.60), (0, 2.05, 0.42), (0, 1.80, 0.16)]), [0.05, 0.10, 0.12, 0.05], around=7, paint=own)
    q.tube(R([(0, 1.75, -0.62), (0, 1.80, -0.92), (0, 1.30, -1.02)]), [0.06, 0.13, 0.04], around=7, paint=own)
    for sx in (-1, 1):
        for z0, z1, z2 in ((0.45, 0.85, 0.55), (-0.45, -0.80, -1.02)):
            q.tube(R([(sx * 0.17, 1.40, z0), (sx * 0.18, 1.02, z1), (sx * 0.18, 0.72, z2)]), [0.13, 0.085, 0.07], around=7, paint=paint)
    rounded(q, (-0.05, 1.90, 0), (0.62, 0.12, 0.56), 0.05, "Coral")
    q.tube([(0, 0.3, 0.0), (0, 4.5, 0.0)], 0.045, "Sun", around=6)
    return q.finish(1)


def tent(name, r, h, colour, two=None, wall=2.2):
    """A round tent: a tall soft roof, a hem in scallops, cream walls, open toward -z."""
    p = Cage(name)
    n, seg = 12, 4
    lathe(p, [(r * 0.90, -1.2), (r * 0.90, wall + 0.05)], n=30, cap0=False, cap1=False, paint=lambda q, nn, i, j: mix("#E4CDBF", CREAM, ease(q.y / wall)))
    for k in range(n):
        c = colour if (k % 2 == 0 or not two) else two
        rows = []
        for f, yy, sc in ((0.03, 1.0, 0), (0.20, 0.70, 0), (0.45, 0.42, 0), (0.74, 0.17, 0), (1.0, 0.0, 0), (1.005, -0.12, 1)):
            row = []
            for j in range(seg + 1):
                a = TAU * (k + j / seg) / n
                bulge = 1 + 0.045 * math.sin(math.pi * j / seg) * (1 if f > 0.1 else 0)
                row.append((math.cos(a) * r * f * bulge, wall + h * yy - (0.10 * h * math.sin(math.pi * j / seg) if sc else 0), math.sin(a) * r * f * bulge))
            rows.append(row)
        p.rows(rows, around=False, cap0=False, cap1=False, out=lambda m: m - vk.U((0, wall - 1, 0)), paint=lambda q, nn, i, j, c=c: mix(mix(c, "#6B2F70", 0.22), mix(c, "#FFFFFF", 0.14), ease(0.15 + 0.8 * (q.y - wall) / h + 0.10 * (j % 4 == 2))))
    q = [(-r * 0.24, 0.0), (-r * 0.24, wall * 0.62), (0, wall * 0.96)]
    p.rows([[(a, b, -r * 0.905 + 0.02 * abs(a)) for a, b in q], [(-a, b, -r * 0.905 + 0.02 * abs(a)) for a, b in q]], "Plum", around=False, cap0=False, cap1=False, out=lambda m: V((0, 1, 0)))
    flag(p, (0, wall + h * 0.96, 0), 1.1, "Sun")
    return p.finish(0)


def flag(p, at, tall, mat):
    x, y, z = at
    p.tube([(x, y, z), (x, y + tall, z)], 0.05, "Cream", around=5)
    for s in (0.0, 0.02):       # (both sides of the cloth)
        q = [[(x + 0.04, y + tall - 0.03, z + s), (x + 0.04, y + tall - 0.46, z + s)], [(x + 0.62, y + tall - 0.10, z + 0.10 + s), (x + 0.62, y + tall - 0.48, z + 0.10 + s)], [(x + 1.15, y + tall - 0.28, z - 0.04 + s), (x + 1.15, y + tall - 0.34, z - 0.04 + s)]]
        p.rows(q, mat, around=False, cap0=False, cap1=False, out=(lambda m, s=s: V((0, 1 if s == 0 else -1, 0))), sway=lambda q, n, i, j: i * 0.5)


def station():
    """Where one gets in: a wooden floor on the fair's side of the ride (its origin the ride's middle, level with the rails, the way out +z), a rail of flags, a bell, the arch one leaves through."""
    p = Cage("Station")
    wood = lambda q, n, i, j: mix("#A2693F", "#DCA469", ease(0.35 + 0.45 * n.y + 0.35 * vk.spot((q.x * 3.0, 0, q.z * 0.35), 1.0, 5)))
    for k in range(9):          # boards along the ride
        x = 1.55 + 0.36 * k
        rounded(p, (x + 0.17, 0.14, -1.0), (0.335, 0.12, 15.0), 0.03, paint=wood)
    for z in (-7.6, -3.6, 0.4, 4.4, 6.0):
        for x in (1.8, 4.5):
            p.tube([(x, -5.0, z), (x, 0.10, z)], 0.13, around=8, paint=white)
    # the rail at the back with little flags
    for k in range(6):
        z = -8.0 + 2.8 * k
        p.tube([(4.7, 0.15, z), (4.7, 1.25, z)], 0.055, around=7, paint=white)
        p.egg((4.7, 1.33, z), (0.09, 0.09, 0.09), "Sun", around=8, along=6)
    for y in (0.62, 1.12):
        p.tube([(4.7, y, -8.0), (4.7, y, 6.0)], 0.038, around=6, paint=white)
    # the bell
    p.tube([(2.6, 0.15, -3.6), (2.6, 2.45, -3.6), (2.6, 2.62, -3.45), (2.6, 2.64, -3.15)], 0.055, around=7, paint=white)
    lathe(p, [(0.21, 0.0), (0.19, 0.05), (0.13, 0.16), (0.10, 0.27), (0.03, 0.31), (0.0, 0.32)], "Sun", at=(2.6, 2.26, -3.12), n=14)
    p.egg((2.6, 2.24, -3.12), (0.05, 0.05, 0.05), "Plum", around=7, along=5)
    # the arch
    for s in (-1, 1):
        p.tube([(s * 2.05, -4.6, 8.2), (s * 2.05, 0.0, 8.2), (s * 2.05, 3.2, 8.2)], 0.15, around=10, paint=white)
        p.egg((s * 2.05, 3.38, 8.2), (0.26, 0.26, 0.26), "Sun", around=12, along=8)
    n = 14
    for k in range(n):
        a0, a1 = math.pi * k / n, math.pi * (k + 1) / n
        c = CORAL if k % 2 == 0 else CREAM
        pt = lambda a, r, z: (-math.cos(a) * (2.05 + r * 0.0) * 1.0 - math.cos(a) * r, 3.0 + math.sin(a) * (1.35 + r), z)
        rows = []
        for z, rr in ((8.05, (0.0, 0.62)), (8.35, (0.0, 0.62))):
            rows.append([pt(a0 + (a1 - a0) * t, r, z) for t, r in ((0, rr[0]), (0.5, rr[0]), (1, rr[0]), (1, rr[1]), (0.5, rr[1]), (0, rr[1]))])
        p.rows(rows, paint=lambda q, nn, i, j, c=c: mix(mix(c, "#6B3A7A", 0.16), mix(c, "#FFFFFF", 0.08), ease(0.5 + 0.5 * nn.y)))
    return p.finish(0)


def lamp():
    """A lamp of the paths: it shines in the evening."""
    p = Cage("Lamp")
    p.tube([(0, -0.5, 0), (0, 0.2, 0), (0, 2.9, 0)], [0.10, 0.075, 0.055], around=7, paint=white)
    p.egg((0, 3.12, 0), (0.24, 0.26, 0.24), "Lamp Glow", around=10, along=7)
    lathe(p, [(0.16, 0.0), (0.10, 0.10), (0.0, 0.13)], "Coral", at=(0, 3.33, 0), n=9)
    return p.finish(0)


def cart():
    """Ice cream, popcorn: one little cart under a striped roof."""
    p = Cage("Cart")
    rounded(p, (0, 0.78, 0), (1.7, 0.80, 1.0), 0.10, paint=tone(TEAL, 0.16, 0.35, 1.2))
    rounded(p, (0, 1.22, 0), (1.85, 0.09, 1.15), 0.04, "Cream")
    for s in (-1, 1):
        lathe_x(p, (s * 0.92, 0.36, 0.0), 0.36, 0.05, "Coral")
        for z in (-0.45, 0.45):
            p.tube([(s * 0.78, 1.2, z), (s * 0.78, 2.35, z)], 0.035, "Cream", around=6)
    n = 8
    for k in range(n):
        c = CORAL if k % 2 == 0 else CREAM
        x0, x1 = -1.05 + 2.1 * k / n, -1.05 + 2.1 * (k + 1) / n
        prof = [(-0.78, 2.18), (-0.74, 2.36), (0.0, 2.72), (0.74, 2.36), (0.78, 2.18)]
        p.rows([[(x0, y, z) for z, y in prof], [(x1, y, z) for z, y in prof]], around=False, cap0=False, cap1=False, out=lambda m: V((0, 0, 1)), paint=lambda q, nn, i, j, c=c: rgb(c))
    return p.finish(0)


def lathe_x(p, at, r, t, mat):
    x, y, z = at
    p.rows([[(x + s * t, y + math.cos(TAU * k / 16) * r * f, z + math.sin(TAU * k / 16) * r * f) for k in range(16)] for s, f in ((-1, 0.6), (-1, 0.94), (0, 1.0), (1, 0.94), (1, 0.6))], mat)


def boat(name, sail, hull="Cream", s=2.4):
    p = Cage(name)
    rows = []
    for x, w, y0 in ((-2.0, 0.55, 0.0), (-1.0, 0.75, -0.25), (0.4, 0.75, -0.28), (1.6, 0.42, -0.12), (2.4, 0.03, 0.25)):
        rows.append([(x * s, 0.55 * s, w * s), (x * s, (y0 + 0.05) * s, w * 0.6 * s), (x * s, y0 * s, 0), (x * s, (y0 + 0.05) * s, -w * 0.6 * s), (x * s, 0.55 * s, -w * s)])
    p.rows(rows, hull)
    p.tube([(0.2 * s, 0.4 * s, 0), (0.2 * s, 5.0 * s, 0)], 0.05 * s, "Cream", around=5)
    c = lambda q, n, i, j: mix(mix(sail, "#5A3A7A", 0.12), sail, 0.4 + 0.6 * q.y / (5 * s))
    p.rows([[(0.1 * s, 4.9 * s, 0.0)], [(0.1 * s, 0.9 * s, 0.03), (-1.0 * s, 0.9 * s, 0.40 * s), (-2.1 * s, 0.95 * s, 0.02), (-1.0 * s, 0.9 * s, 0.30 * s)]], paint=c)
    p.rows([[(0.32 * s, 4.4 * s, 0.0)], [(2.2 * s, 0.7 * s, 0.02), (1.2 * s, 0.75 * s, 0.30 * s), (0.36 * s, 0.8 * s, 0.02), (1.2 * s, 0.75 * s, 0.20 * s)]], paint=c)
    return p.finish(0)


# collection: what is in it
ALL = {
    "The ride": [car, balloon, big_balloon, beam, lambda: frame("BeamPosts", 1.95, 2.35), lambda: frame("BoardPosts", 2.62, 1.92), station],
    "The fair": [wheel_rim, wheel_legs, lambda: cabin("Cabin0", CORAL), lambda: cabin("Cabin1", SUN), lambda: cabin("Cabin2", TEAL), lambda: cabin("Cabin3", SKY), carousel_top, carousel_foot,
                 lambda: horse("Horse0", "#FFFFFF", CORAL), lambda: horse("Horse1", "#C98B5E", CREAM), lambda: horse("Horse2", "#8FA4C8", SUN),
                 lambda: tent("TentCoral", 3.4, 3.8, CORAL), lambda: tent("TentSky", 3.4, 3.8, SKY), lambda: tent("TentTeal", 3.2, 3.6, TEAL), lambda: tent("TentSun", 3.4, 3.8, SUN), lambda: tent("TentBig", 5.4, 6.2, CORAL, CREAM, 2.8), lamp, cart,
                 lambda: boat("Boat0", CORAL), lambda: boat("Boat1", SUN), lambda: boat("Boat2", "#FFFFFF"), lambda: boat("Boat3", SKY)],
}


def make():
    """All of them side by side in ride.blend."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    x = 0.0
    for name, makers in ALL.items():
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
        for f in makers:
            o = f()
            for k in list(o.users_collection):
                k.objects.unlink(o)
            c.objects.link(o)
            w = max(1.5, o.dimensions.x) if o.dimensions.x else 3.0
            bpy.context.view_layer.update()
            w = max(1.5, o.dimensions.x)
            o.location.x = -(x + w / 2)        # (only where it stands in the file: the export takes it from its own origin)
            x += w + 1.0
    text = bpy.data.texts.new("Export to Tundu")
    text.write("import sys, importlib\nsys.path.insert(0, bpy.path.abspath('//') if 'bpy' in dir() else '')\nimport bpy\nsys.path.insert(0, bpy.path.abspath('//'))\nimport togame\nimportlib.reload(togame)\ntogame.things()\n")
    bpy.ops.wm.save_as_mainfile(filepath=kit.BLEND, compress=True)
    for o in bpy.data.objects:
        me = vk.made(o)
        print("NOTE", o.name, vk.tris(me), "triangles")


def picture(path):
    """All of them in one row of pictures."""
    import view
    view.sheet(path)
