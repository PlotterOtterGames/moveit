"""What stands on the fairground: the big wheel, the carousel, round tents (Blender's axes for where; g(x, y) is set to the height of the ground)."""
import math

import vk
import lk
from lk import CORAL, CREAM, SKY, SUN, TAU, TEAL, Cage, Matrix, V, at, ease, lathe, mix, rounded, tone


def g(x, y):
    return 0.0


def wheel(x, y, turn, R=10.5):
    """The big wheel: two white rims, plain cabins in four colours."""
    z = g(x, y) + R + 2.6
    p = Cage("Wheel")
    pale = lambda q, n, i, j: mix("#D5CBE6", "#FFFFFF", ease(0.4 + 0.5 * n.y - 0.2 * n.x))
    ring = lambda r, o, k=72: [(math.cos(TAU * i / k) * r, math.sin(TAU * i / k) * r, o) for i in range(k + 1)]
    for o in (-0.75, 0.75):
        p.tube(ring(R, o), 0.17, around=8, paint=pale, caps=False)
        p.tube(ring(R * 0.80, o), 0.10, around=7, paint=pale, caps=False)
        for i in range(12):
            a = TAU * i / 12
            p.tube([(0, 0, o * 0.7), (math.cos(a) * R, math.sin(a) * R, o)], 0.085, around=6, paint=pale)
            b = TAU * (i + 0.5) / 12
            p.tube([(math.cos(a) * R * 0.8, math.sin(a) * R * 0.8, o), (math.cos(b) * R, math.sin(b) * R, o)], 0.05, around=5, paint=pale)
            p.tube([(math.cos(b) * R, math.sin(b) * R, o), (math.cos(a + TAU / 12) * R * 0.8, math.sin(a + TAU / 12) * R * 0.8, o)], 0.05, around=5, paint=pale)
    red = lambda q, n, i, j: mix("#C2434F", CORAL, ease(0.4 + 0.6 * n.y))
    lathe_ = [[(math.cos(TAU * j / 20) * r, math.sin(TAU * j / 20) * r, o) for j in range(20)] for o, r in ((-1.35, 0.3), (-1.3, 0.75), (1.3, 0.75), (1.35, 0.3))]
    p.rows(lathe_, paint=red)
    for o in (-1.55, 1.55):
        for sx in (-1, 1):
            p.tube([(0, 0.2, o), (sx * R * 0.46, -R - 3.2, o * 2.0)], 0.27, around=10, paint=red)
        p.tube([(-R * 0.23, -R * 0.58, o * 1.45), (R * 0.23, -R * 0.58, o * 1.45)], 0.16, around=8, paint=red)
    o = p.finish(0)
    at(o, x, y, z, turn)
    cabins = []
    for c in (CORAL, SUN, TEAL, SKY):
        q = Cage("Cabin")
        lathe(q, [(0.25, -1.75), (0.72, -1.68), (0.92, -1.30), (0.95, -0.92), (0.86, -0.90), (0.80, -1.2), (0.2, -1.25)], n=20, paint=tone(c, 0.2, -1.75, -0.9))
        lathe(q, [(1.16, 0.02), (1.20, -0.06), (1.08, 0.10), (0.62, 0.42), (0.10, 0.56), (0.0, 0.58)], n=20, paint=tone(c, 0.14, 0, 0.55))
        for k in range(4):
            a = TAU * (k + 0.5) / 4
            q.tube([(math.cos(a) * 0.86, -1.0, math.sin(a) * 0.86), (math.cos(a) * 0.86, 0.08, math.sin(a) * 0.86)], 0.045, "Cream", around=6)
        cabins.append(q.finish(1))
        cabins[-1].location = (0, 0, -300)
    for i in range(12):
        a = TAU * (i + 0.18) / 12
        t = Matrix.Rotation(math.radians(turn), 3, "Z") @ V((-math.cos(a) * R, 0, math.sin(a) * R))
        lk.twin(cabins[i % 4], x + t.x, y + t.y, z + t.z, turn)


def carousel(x, y, size=1.0):
    p = Cage("Carousel")
    lathe(p, [(5.4, -0.6), (5.5, 0.30), (5.35, 0.42), (0.0, 0.44)], n=48, paint=lambda q, n, i, j: rgbm("#FFF0D2") if i > 0 else rgbm(CORAL))
    lathe(p, [(1.35, 0.4), (1.35, 4.2)], n=20, paint=tone(CREAM, 0.12, 0, 4))
    n, seg = 16, 3

    def roof(q0, r0, y0, r1, y1, top):
        for k in range(n):
            c = CORAL if k % 2 == 0 else CREAM
            rows = []
            for r, h, sc in ((r1, y1, 0), (r0 * 0.72, y1 - (y1 - y0) * 0.62, 0), (r0, y0, 0), (r0 * 1.005, y0 - 0.55, 1)):
                rows.append([(math.cos(TAU * (k + j / seg) / n) * r, h - (0.22 * math.sin(math.pi * j / seg) if sc else 0), math.sin(TAU * (k + j / seg) / n) * r) for j in range(seg + 1)])
            q0.rows(rows, around=False, cap0=False, cap1=False, out=lambda m: m - vk.U((0, 2.0, 0)), paint=lambda q, nn, i, j, c=c: mix(mix(c, "#6B3A7A", 0.14), mix(c, "#FFFFFF", 0.10), ease((q.y - y0 + 0.5) / 2.5)))
    roof(p, 5.9, 4.35, 0.25, 7.2, 0)
    lathe(p, [(0.26, 7.1), (0.30, 7.4), (0.0, 7.75)], "Sun", n=14)
    o = p.finish(0)
    at(o, x, y, g(x, y), 0, size)
    # what one rides on: a plain little horse in three colours
    horses = []
    for c, mane in (("#FFFFFF", CORAL), ("#C98B5E", CREAM), ("#8FA4C8", SUN)):
        q = Cage("Horse")
        paint = lambda a, nn, i, j, c=c: mix(mix(c, "#6B4A80", 0.22), c, ease(0.45 + 0.5 * nn.y))
        q.egg((0, 1.55, 0), (0.34, 0.36, 0.72), around=14, along=9, paint=paint)
        q.tube([(0, 1.65, 0.42), (0, 2.05, 0.72), (0, 2.42, 0.86)], [0.27, 0.20, 0.17], around=10, paint=paint)
        q.egg((0, 2.42, 1.02), (0.16, 0.17, 0.33), turn=Matrix.Rotation(0.45, 3, "X"), around=10, along=7, paint=paint)
        q.tube([(0, 2.72, 0.80), (0, 2.45, 0.60), (0, 2.05, 0.42), (0, 1.80, 0.16)], [0.05, 0.10, 0.12, 0.05], around=8, paint=lambda *a, mane=mane: rgbm(mane))
        q.tube([(0, 1.75, -0.62), (0, 1.80, -0.92), (0, 1.30, -1.02)], [0.06, 0.13, 0.04], around=8, paint=lambda *a, mane=mane: rgbm(mane))
        for sx in (-1, 1):
            for z0, z1, z2 in ((0.45, 0.85, 0.55), (-0.45, -0.80, -1.02)):
                q.tube([(sx * 0.17, 1.40, z0), (sx * 0.18, 1.02, z1), (sx * 0.18, 0.72, z2)], [0.13, 0.085, 0.07], around=8, paint=paint)
        rounded(q, (0, 1.90, -0.05), (0.56, 0.12, 0.62), 0.06, "Coral")
        q.tube([(0, 0.3, 0.0), (0, 4.5, 0.0)], 0.045, "Sun", around=7)
        horses.append(q.finish(1))
        horses[-1].location = (0, 0, -300)
    for k in range(9):
        a = TAU * k / 9 + 0.2
        up = 0.30 * math.sin(k * 2.4)
        lk.twin(horses[k % 3], x + math.cos(a) * 3.9 * size, y + math.sin(a) * 3.9 * size, g(x, y) + (0.35 + up) * size, math.degrees(a) + 180, size)


def rgbm(c):
    return vk.rgb(c)


def tent(x, y, r, h, colour, turn=0.0, two=None, wall=2.2):
    """A round tent: a tall soft roof, a hem in scallops, cream walls, open at the front."""
    p = Cage("Tent")
    n, seg = 12, 4
    lathe(p, [(r * 0.90, -1.0), (r * 0.90, wall)], n=36, paint=lambda q, nn, i, j: mix("#E4CDBF", CREAM, ease(q.y / wall)))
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
    q = [(-r * 0.24, 0.0), (-r * 0.24, wall * 0.62), (0, wall * 0.96), (r * 0.24, wall * 0.62), (r * 0.24, 0)]
    p.rows([[(a, b, r * 0.905 - 0.02 * abs(a)) for a, b in q[:3]], [(-a, b, r * 0.905 - 0.02 * abs(a)) for a, b in q[:3]]], "Plum", around=False, cap0=False, cap1=False, out=lambda m: V((0, -1, 0)))
    p.tube([(0, wall + h * 0.96, 0), (0, wall + h + 1.1, 0)], 0.05, "Cream", around=6)
    p.rows([[(0.04, wall + h + 1.05, 0), (0.04, wall + h + 0.62, 0)], [(0.62, wall + h + 0.98, 0.10), (0.62, wall + h + 0.60, 0.10)], [(1.15, wall + h + 0.80, -0.04), (1.15, wall + h + 0.74, -0.04)]], "Sun", around=False, cap0=False, cap1=False, out=lambda m: V((0, -1, 0)))
    o = p.finish(0)
    at(o, x, y, g(x, y), turn)


