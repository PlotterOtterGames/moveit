"""Look 3, "quick ones": a joke every five seconds, one after another, ever faster. Here: don't let the ice cream fall."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
import lk
from lk import CORAL, CREAM, SKY, SUN, TAU, TEAL, Cage, Matrix, V, at, ease, lathe, mix, ramp, rounded, spot, tone, vk

args, opt = lk.options()
lk.clear()
rnd = random.Random(5)
import fair  # noqa: E402
import meadow  # noqa: E402
ground = meadow.make(rnd, fence=False, clear=2.6)


def cart(x, y, turn=0.0):
    """The ice cream man's: a rounded box on two wheels, a shade over it, three lids."""
    p = Cage("Cart")
    rounded(p, (0, 0.72, 0), (1.70, 0.80, 0.86), 0.12, paint=lambda q, n, i, j: mix("#E3CFC4", CREAM, ease(0.35 + 0.5 * q.y + 0.2 * n.y)))
    rounded(p, (0, 0.52, 0), (1.725, 0.14, 0.885), 0.05, "Coral")
    rounded(p, (0, 1.155, 0), (1.82, 0.09, 0.98), 0.04, paint=lambda q, n, i, j: mix("#D8E3EA", "#FFFFFF", 0.5 + 0.5 * n.y))
    for k in range(3):
        lathe(p, [(0.205, 1.19), (0.215, 1.215), (0.17, 1.25), (0.05, 1.265), (0.05, 1.31), (0.0, 1.32)], at=(-0.55 + 0.55 * k, 0, 0.05), n=22, paint=lambda q, n, i, j: mix("#C4D2DE", "#FFFFFF", ease(0.4 + 0.6 * n.y)))
    # a big cone painted on its front
    p.rows([[(-0.15, 0.80, 0.436), (0.15, 0.80, 0.436)], [(-0.004, 0.60, 0.436), (0.004, 0.60, 0.436)]], "Straw", around=False, cap0=False, cap1=False, out=lambda m: V((0, -1, 0)))
    for x0, y0, r, c in ((-0.09, 0.86, 0.095, "Pink"), (0.09, 0.86, 0.095, "Sun"), (0.0, 0.97, 0.095, "Teal")):
        p.rows([[(x0 + math.cos(TAU * j / 24) * r * f, y0 + math.sin(TAU * j / 24) * r * f, 0.434 + 0.012 * (1 - f)) for j in range(24)] for f in (1, 0.6)] + [[(x0, y0, 0.45)]], c, cap0=False, cap1=False, out=lambda m: V((0, -1, 0)))
    for s in (-1, 1):
        for r0, r1, m, w in ((0.30, 0.245, "Rubber", 0.05),):
            p.rows([[(s * 0.55 + math.cos(TAU * j / 28) * r, 0.30 + math.sin(TAU * j / 28) * r, 0.47 + z) for j in range(28)] for r, z in ((r1, -w), (r0, -w), (r0, w), (r1, w))], m, cap0=False, cap1=False)
        for k in range(8):
            a = TAU * k / 8
            p.tube([(s * 0.55, 0.30, 0.47), (s * 0.55 + math.cos(a) * 0.255, 0.30 + math.sin(a) * 0.255, 0.47)], 0.014, "Cream", around=6)
        p.egg((s * 0.55, 0.30, 0.48), (0.05, 0.05, 0.05), "Coral")
    o = p.finish(1)
    at(o, x, y, ground(x, y), turn)
    import beach
    q = beach.parasol("Shade", CORAL, tilt=4, r=1.45, h=2.45)
    at(q, x + 0.1, y + 0.25, ground(x, y) + 0.25, turn)


cart(2.75, 1.55, -14)

# the tower
FLAVOURS = ["#F78FB3", "#FFF1CF", "#8FD3A0", "#8A5A44", "#9B8BEA", "#FF9F55", "#F78FB3", "#7CCBF0", "#FFF1CF"]
B0 = V((-0.47, -0.34, 1.02))


def tower(k):
    """The middle of the k-th scoop: it leans over more and more to the right."""
    t = k / 8
    return B0 + V((-0.10 * math.sin(t * 3.0) + 0.95 * t ** 2.2 - 0.05 * math.sin(t * 8), 0.0, 0.15 + 0.212 * k - 0.20 * t ** 2.4))


def scoop(c, k, r):
    q = Cage("Scoop %d" % k)
    n, m = 40, 18
    rows = []
    for i in range(m + 1):
        v = math.pi * i / m
        row = []
        for j in range(n if 0 < i < m else 1):
            a = TAU * j / n
            d = V((math.cos(a) * math.sin(v), math.cos(v), math.sin(a) * math.sin(v)))
            rim = math.exp(-((d.y + 0.42) / 0.16) ** 2)           # (the soft skirt a scoop has)
            f = 1 + 0.030 * spot(d, 3.0, k) + 0.018 * spot(d, 8.0, k + 3) + rim * (0.16 + 0.07 * spot((math.cos(a) * 2, 0, math.sin(a) * 2), 1.6, k))
            row.append((d.x * r * f, d.y * r * 0.92 * (0.72 if d.y < -0.5 else 1), d.z * r * f))
        rows.append(row)
    lo, hi = mix(c, "#7A3A5E", 0.20), mix(c, "#FFFFFF", 0.18)
    q.rows(rows, paint=lambda p_, nn, i, j: mix(lo, hi, ease(0.45 + 0.5 * nn.y + 0.10 * spot(p_, 14, k))))
    o = q.finish(1)
    return o


for k in range(9):
    a, b = tower(max(0, k - 0.5)), tower(k + 0.5)
    at(scoop(FLAVOURS[k], k, 0.185 - 0.003 * k), *tower(k), size=1.0, lean=math.degrees(math.atan2((b - a).x, (b - a).z)))
top = tower(8.0)
p = Cage("Cherry")
p.egg((0, 0, 0), (0.075, 0.070, 0.075), around=16, along=11, paint=lambda q, n, i, j: mix("#B81E3C", "#FF4B5C", ease(0.5 + 0.5 * n.y)))
p.tube([(0, 0.05, 0), (0.02, 0.14, 0), (0.08, 0.21, 0)], [0.010, 0.007, 0.010], "Leaf", around=7)
at(p.finish(1), top.x + 0.17, top.y - 0.02, top.z + 0.155, lean=30)
# its cone
p = Cage("Cone")
wa = lambda q, n, i, j: mix("#C77F36", "#F6C06A", ease(0.5 + 0.35 * n.y) if (i + j) % 2 else 0.15)
lathe(p, [(0.012, -0.44), (0.045, -0.36), (0.125, -0.10), (0.172, 0.06), (0.182, 0.10), (0.165, 0.11), (0.10, 0.09)], n=20, paint=lambda q, n, i, j: mix("#D08A3E", "#F8C878", ease(0.35 + 0.65 * (0.5 + 0.5 * math.sin(math.atan2(q.z, q.x) * 7 + q.y * 38)) * (0.5 + 0.5 * math.sin(math.atan2(q.z, q.x) * 7 - q.y * 38)) + 0.2)))
cone = at(p.finish(1), B0.x, B0.y, B0.z, lean=-4)

kid = lk.Kid("You", 2)
kid.turn("Chest", "z", 15); kid.aim("Head", (0.06, 1, -0.38))
kid.stand(Matrix.Translation((-0.98, -0.02, 0.01)) @ Matrix.Rotation(math.radians(24), 4, "Z") @ Matrix.Scale(1.06, 4))


def reach(side, target, out):
    """The hand to a place: two bones, the elbow outward."""
    s = kid.where("UpperArm." + side, False)
    t = V(target)
    a, b = (kid.bone("UpperArm." + side).length * 1.06, kid.bone("LowerArm." + side).length * 1.06)
    d = t - s
    L = min(d.length, a + b - 0.002)
    d.normalize()
    x = (a * a - b * b + L * L) / (2 * L)
    h = math.sqrt(max(0, a * a - x * x))
    o = V(out)
    o = (o - d * o.dot(d)).normalized()
    e = s + d * x + o * h
    un = kid.rig.matrix_world.to_3x3().normalized().inverted()
    f = lambda v: (lambda q: (q.x, q.z, -q.y))(un @ v)
    kid.aim("UpperArm." + side, f(e - s)); kid.aim("LowerArm." + side, f(t - e)); kid.aim("Hand." + side, f((t - e).normalized() + V((0, 0, 0.5))))


reach("L", (B0.x + 0.135, B0.y + 0.03, B0.z - 0.14), (0.4, 0.5, -1.0))
reach("R", (B0.x - 0.135, B0.y + 0.03, B0.z - 0.14), (-0.3, -0.9, -1.0))
kid.leg("R", (-0.42, -0.90, 0.12), (-0.70, -0.68, -0.25)); kid.aim("Foot.R", (-0.80, -0.30, 0.45))
kid.leg("L", (0.10, -1.0, 0.10), (0.02, -1, -0.12))
kid.stand(kid.rig.matrix_world)

d = lk.Dino("Cheer", 12)
d.turn("Neck", "z", 8); d.turn("Head", "z", 12); d.turn("Head", "x", -14)
d.stand(Matrix.Translation((1.12, 0.10, 0.0)) @ Matrix.Rotation(math.radians(-24), 4, "Z") @ Matrix.Scale(0.86, 4))

# where the last one fell: a splash, its cone upside down in it
p = Cage("Splash")
n = 72
lobes = lambda t: 1 + 0.20 * math.sin(t * 5 + 0.6) + 0.12 * math.sin(t * 8 + 2.0) + 0.06 * math.sin(t * 13)
ring = lambda k, y: [(math.cos(TAU * j / n) * 0.30 * k * lobes(TAU * j / n) ** k, y, math.sin(TAU * j / n) * 0.21 * k * lobes(TAU * j / n) ** k) for j in range(n)]
pink = lambda q, nn, i, j: mix("#D9668F", "#FFB6CE", ease(0.35 + 0.65 * nn.y))
p.rows([ring(1.0, 0.001), ring(0.985, 0.020), ring(0.90, 0.034), ring(0.55, 0.040), [(0, 0.042, 0)]], paint=pink)
for x, z, r in ((0.44, 0.10, 0.045), (-0.42, 0.14, 0.036), (0.36, -0.16, 0.028), (-0.30, -0.20, 0.024)):
    p.egg((x, 0.008, z), (r * 1.3, 0.018, r), around=14, along=7, paint=pink)
at(p.finish(0), 0.24, -0.06, 0.0, size=0.92)
at(scoop("#F78FB3", 11, 0.150), 0.24, -0.06, 0.080, size=(0.92, 0.92, 0.75))
c2 = lk.twin(cone, 0.215, -0.62, 0.26, 0, 0.86)
c2.matrix_world = Matrix.Translation((0.255, -0.06, 0.205)) @ Matrix.Rotation(math.radians(168), 4, "Y") @ Matrix.Rotation(math.radians(-6), 4, "X") @ Matrix.Scale(0.86, 4)
for i in range(46):
    x, y = rnd.uniform(-4.5, 4.5), rnd.uniform(-1.6, 4.4)
    if (abs(x) < 1.9 and -0.9 < y < 0.8) or (1.6 < x < 4.2 and 0.6 < y < 2.6):
        continue
    lk.grow(rnd.choice(("Tuft", "Tuft", "FlowersA", "GrassTall")), x, y, ground(x, y) - 0.01, rnd.uniform(0, 360), rnd.uniform(0.45, 0.70))

lk.world([(0.0, "#F3FAF6"), (0.10, "#C9ECF8"), (0.32, "#79C8F4"), (0.75, "#3C97E4")], 0.95)
lk.sun((-0.50, -0.62, 0.66), 4.0, "#FFE6BE", 1.5)
lk.haze("#CDEAF4", 14, 160, 0.55)
lk.lamp("Fill", (3.0, -6.0, 3.0), 3.0, 70, "#FFF2E4", (0, 0, 1.2))
lk.camera((0.0, -7.6, 1.75), (0.12, 0, 1.62), 28.5)
lk.shoot(args[0], opt("--samples", 48), opt("--part", 0.5), exposure=0.05)
