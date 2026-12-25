"""Look 1, "the ride": one roller coaster through the whole fair. You stand in the front car, Dino beside you."""
import json
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
import lk
from lk import CORAL, CREAM, SKY, SUN, TAU, TEAL, Cage, Matrix, V, at, ease, grow, lathe, mix, ramp, rounded, smooth, spot, tone, vk

args, opt = lk.options()
lk.clear()
rnd = random.Random(4)

# ------------------------------------------------------------------------------------------------ the land

SEA = 0.0


def land(x, y):
    """The hill the ride comes down from, the fair on its foot, the shore."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    h = 2.2 + 9.0 * (1 - smooth(-8, 36, y + 0.10 * np.abs(x)))
    h = h + 5.0 * smooth(20, 62, -x) * (1 - smooth(60, 100, y)) + 6.5 * smooth(30, 70, x) * (1 - smooth(50, 105, y))
    h = h + 0.35 * lk.cloudy(x * 0.09, y * 0.09, 3) * smooth(4, 14, y)
    s = 96 + 5 * np.sin(x * 0.045 + 1.0) + 2.0 * np.sin(x * 0.12)
    return h - (h + 3.0) * smooth(-16, 8, y - s)


PATHS = [[(-26, 40), (-12, 47), (2, 52), (14, 60), (24, 74), (30, 92)], [(-12, 47), (-16, 62), (-10, 78), (-4, 95)], [(14, 60), (2, 72), (-10, 78)], [(2, 52), (6, 40), (18, 34), (34, 36)]]


def path_far(x, y):
    d = np.full_like(x, 1e9)
    for p in PATHS:
        for (a, b), (c, e) in zip(p, p[1:]):
            t = np.clip(((x - a) * (c - a) + (y - b) * (e - b)) / ((c - a) ** 2 + (e - b) ** 2), 0, 1)
            d = np.minimum(d, np.hypot(x - a - t * (c - a), y - b - t * (e - b)))
    return d


def ground():
    x, y = np.meshgrid(np.linspace(-120, 120, 900), np.linspace(-10, 118, 900))
    z = land(x, y)
    g, g2, g3, sand, wet = [np.array(vk.rgb(c)) for c in ("#6CC457", "#B2E063", "#33965E", "#F9DCA2", "#E7C08A")]
    a = 0.5 + 0.60 * lk.cloudy(x * 0.075, y * 0.10, 11) + 0.2 * lk.cloudy(x * 0.22, y * 0.3, 12)
    c = g + (g2 - g) * smooth(0.40, 0.95, a)[..., None] + (g3 - g) * (0.8 * smooth(0.50, 0.02, a))[..., None]
    c = c * (1 + 0.05 * lk.cloudy(x * 2.2, y * 0.9, 21))[..., None]
    d = path_far(x, y) + 0.35 * lk.cloudy(x * 0.8, y * 0.8, 7)
    on = 1 - smooth(1.55, 1.75, d)
    c = c + (g3 * 0.95 - c) * (0.45 * (1 - smooth(1.7, 2.6, d)) * (1 - on))[..., None]
    c = c + (np.array(vk.rgb("#FFD9A0")) * (1 + 0.03 * lk.cloudy(x * 3, y * 3, 5))[..., None] - c) * on[..., None]
    b = smooth(1.75, 1.25, z + 0.12 * lk.cloudy(x * 0.6, y * 0.6, 9)) * smooth(60, 80, y)
    c = c + (sand - c) * b[..., None]
    c = c + (wet - c) * (smooth(0.35, 0.05, z) * 0.8)[..., None]
    lk.sheet("Land", x, y, z, c)
    # the sea: green where it's shallow
    x, y = np.meshgrid(np.concatenate([np.linspace(-900, -130, 30), np.linspace(-120, 120, 400), np.linspace(130, 900, 30)]), np.concatenate([np.linspace(70, 150, 260), np.geomspace(151, 1500, 120)]))
    deep = np.where(np.abs(x) < 125, -land(x, y), 3.0)
    t = smooth(0.0, 2.6, deep) * 0.55 + 0.45 * smooth(105, 420, y)
    c = np.stack([np.interp(t, [0, 0.18, 0.5, 0.75, 1], [vk.rgb(q)[i] for q in ("#C6F3E2", "#74E0D6", "#36C2D4", "#2D9FDB", "#4BA9E6")]) for i in range(3)], -1)
    foam = smooth(0.16, 0.02, np.abs(deep - 0.10 - 0.05 * np.sin(x * 0.5)))
    c = c + (1 - c) * (0.8 * foam)[..., None]
    c = c * (1 + 0.04 * lk.cloudy(x * 0.10, y * 0.5, 2) * smooth(500, 120, y))[..., None]
    lk.sheet("Sea", x, y, np.full_like(x, SEA) + 0.0, c, 0.42)


def ridge(name, y, hills, stops, seed):
    x = np.linspace(-1000, 1000, 500)
    top = np.zeros_like(x)
    for m, h, w in hills:
        top = np.maximum(top, h * np.exp(-((x - m) / w) ** 2))
    top = top * (1 + 0.10 * lk.cloudy(x * 0.02, x * 0 + seed, seed) + 0.015 * lk.cloudy(x * 0.06, x * 0, seed))
    k = np.linspace(0, 1, 24)[:, None]
    X, Z = np.repeat(x[None], 24, 0), top[None] * k - 2
    Y = y + 60 * k + 0 * X
    C = np.stack([np.interp(np.clip(k + 0.10 * lk.cloudy(X * 0.03, Z * 0.05, seed), 0, 1), [t for t, _ in stops], [vk.rgb(c)[i] for _, c in stops]) for i in range(3)], -1)
    lk.sheet(name, X, Y, Z, C)


ground()
ridge("Cape", 420, [(-330, 62, 120), (-200, 36, 70), (-520, 80, 150)], [(0, "#E8D0A0"), (0.10, "#74B26A"), (0.6, "#5FA86B"), (1, "#A6D67C")], 3)
ridge("Isle", 640, [(250, 46, 80), (340, 74, 70), (450, 40, 90)], [(0, "#8DC0B0"), (0.5, "#78B3A8"), (1, "#B5DCC0")], 5)
ridge("Peaks", 1100, [(-420, 170, 160), (-190, 120, 130), (40, 70, 150), (260, 110, 130), (560, 190, 200)], [(0, "#8FB9DF"), (0.6, "#A4C6E8"), (1, "#DCEBF8")], 8)


# ------------------------------------------------------------------------------------------------ the ride

WAY = [(0.0, -16, 16.4), (0.0, -8, 15.9), (0.0, 0, 14.8), (0.1, 6, 13.7), (0.5, 12, 12.7), (2.6, 19, 11.3), (7.0, 26.5, 9.0), (13.5, 32, 7.8), (20.5, 38, 9.4), (23.5, 47, 12.4), (20.0, 56, 14.6), (10.5, 61, 13.6), (0.0, 61, 10.2), (-9.0, 57, 7.6), (-17.0, 52, 7.4), (-26.0, 54, 9.6), (-32.0, 62, 12.0), (-30.0, 72, 12.2), (-20.0, 77, 9.8), (-8, 78, 7.0), (6, 80, 7.2)]


def catmull(P, n):
    P = [V(p) for p in P]
    P = [2 * P[0] - P[1]] + P + [2 * P[-1] - P[-2]]
    out = []
    for i in range(1, len(P) - 2):
        a, b, c, d = P[i - 1:i + 3]
        for k in range(n):
            t = k / n
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [P[-2].copy()]


fine = catmull(WAY, 40)
L = [0.0]
for a, b in zip(fine, fine[1:]):
    L.append(L[-1] + (b - a).length)


def on(s):
    """The ride's frame s metres along it: (place, right, ahead, up), leaning into its bends."""
    s = max(0.05, min(L[-1] - 0.05, s))
    i = max(1, min(len(L) - 2, int(np.searchsorted(L, s))))
    p = fine[i - 1].lerp(fine[i], (s - L[i - 1]) / max(1e-6, L[i] - L[i - 1]))
    a, b = max(0, i - 14), min(len(fine) - 1, i + 14)
    t = (fine[min(i + 3, len(fine) - 1)] - fine[max(i - 4, 0)]).normalized()
    t0, t1 = (fine[i] - fine[a]), (fine[b] - fine[i])
    bend = math.atan2(t0.x * t1.y - t0.y * t1.x, t0.x * t1.x + t0.y * t1.y)
    r = t.cross(V((0, 0, 1))).normalized()
    r = (Matrix.Rotation(max(-0.7, min(0.7, -bend * 1.05)), 3, t) @ r).normalized()
    return p, r, t, r.cross(t).normalized()


S0 = next(L[i] for i, p in enumerate(fine) if p.y >= 0)


def swept(name, x, z, r, colour, step=0.35, n=10, s0=0.0, s1=None):
    p = Cage(name)
    pts = [on(s) for s in np.arange(s0, s1 or L[-1], step)]
    q = [vk.back(c + a * x + u * z) for c, a, t, u in pts]
    p.tube([tuple(v) for v in q], r, around=n, paint=lambda q, n, i, j: mix(mix(colour, "#5A2A6B", 0.16), mix(colour, "#FFFFFF", 0.12), 0.5 + 0.5 * n.y))
    return p.finish(0)


RAIL, SPINE, POST = CREAM, CORAL, "#FFFFFF"
for s in (-1, 1):
    swept("Rail", s * 0.62, 0.0, 0.065, RAIL)
swept("Spine", 0, -0.42, 0.17, SPINE, n=14)
p = Cage("Ties")
for s in np.arange(0.4, L[-1], 1.05):
    c, a, t, u = on(s)
    k = [vk.back(c + a * (d * 0.62) + u * h) for d, h in ((-1, -0.02), (-0.45, -0.24), (0, -0.33), (0.45, -0.24), (1, -0.02))]
    p.tube([tuple(q) for q in k], [0.045, 0.055, 0.075, 0.055, 0.045], around=7, paint=lambda q, n, i, j: mix(mix(SPINE, "#5A2A6B", 0.20), SPINE, 0.5 + 0.5 * n.y))
p.finish(0)
p = Cage("Posts")
for s in np.arange(5.0, L[-1] - 2, 7.4):
    c, a, t, u = on(s)
    foot = c + u * -0.45
    g = float(land(foot.x, foot.y))
    if foot.z - g < 1.0:
        continue
    out = V((a.x, a.y, 0)).normalized()
    white = lambda q, n, i, j: mix("#C9BCDD", "#FFFFFF", ease(0.35 + 0.5 * n.x * -1 + 0.25 * n.y))
    for d in (-1, 1):
        w = 0.16 * (foot.z - g)
        p.tube([tuple(vk.back(V((foot.x, foot.y, g - 0.6)) + out * d * (0.25 + w))), tuple(vk.back(foot + out * d * 0.12))], 0.115, around=10, paint=white)
    for z in np.arange(g + 2.6, foot.z - 1.2, 3.0):
        k = (foot.z - z)
        w = 0.25 * k / max(0.1, foot.z - g) + 0.16 * k
        p.tube([tuple(vk.back(V((foot.x, foot.y, z)) - out * w)), tuple(vk.back(V((foot.x, foot.y, z)) + out * w))], 0.070, around=8, paint=white)
p.finish(0)


def frame(s, x=0.0, y=0.0, z=0.0):
    """A thing standing on the ride: its right, ahead, up are the ride's."""
    c, a, t, u = on(s)
    m = Matrix((a, t, u)).transposed().to_4x4()
    return Matrix.Translation(c + a * x + t * y + u * z) @ m


def car(colour, stripe=CREAM, name="Car"):
    """A round tub on four wheels; its own axes: x right, y up, z back toward the viewer (it drives away from us)."""
    p = Cage(name)
    n = 40
    W, D = 0.86, 1.06

    def ring(k, y, top=False, lift=0.0):
        out = []
        for j in range(n):
            a = TAU * (j + 0.5) / n
            c, s = math.cos(a), math.sin(a)
            e = 2 / 3.4
            x, z = math.copysign(abs(c) ** e, c) * W * k, math.copysign(abs(s) ** e, s) * D * k
            h = y
            if top:      # high behind the riders, low where one gets in, a round nose
                f = z / D
                h = y + 0.17 * ease((f - 0.30) / 0.62) + 0.20 * ease((-f - 0.45) / 0.55)
            out.append((x, h + lift, z))
        return out
    lo, hi = mix(colour, "#3B2A7A", 0.28), mix(colour, "#FFFFFF", 0.10)
    paint = lambda q, nn, i, j: mix(lo, hi, ease(0.20 + 0.75 * q.y / 0.95 + 0.15 * nn.y)) if i not in (4, 5) else mix("#E9DCCB", stripe, 0.6 + 0.4 * nn.y)
    rows = [ring(0.50, 0.02), ring(0.80, 0.05), ring(0.94, 0.14), ring(0.985, 0.255), ring(1.0, 0.262), ring(1.012, 0.355), ring(1.012, 0.362), ring(1.02, 0.47, True), ring(1.02, 0.57, True), ring(0.985, 0.615, True), ring(0.935, 0.575, True), ring(0.90, 0.42, True), ring(0.86, 0.26), ring(0.5, 0.24)]
    p.rows(rows, paint=paint, cap0=True, cap1=True)
    for x in (-0.62, 0.62):
        for z in (-0.62, 0.62):
            q = [[(x + s * 0.09, 0.0 + math.cos(TAU * k / 18) * r, z + math.sin(TAU * k / 18) * r) for k in range(18)] for s, r in ((-1, 0.08), (-1, 0.15), (-0.7, 0.175), (0.7, 0.175), (1, 0.15), (1, 0.08))]
            p.rows(q, "Rubber")
    rounded(p, (0, 0.03, 0), (1.15, 0.10, 1.5), 0.05, "Plum")
    rounded(p, (0, 0.20, D * 1.02), (0.95, 0.13, 0.12), 0.06, "Rubber")
    return p.finish(1)


def flip(m):
    """(a car's own z is toward the viewer; Blender's frame has the ride's way as y)"""
    return m


CAR = S0
tub = car("#3E9CEB")
tub.matrix_world = frame(CAR, z=0.17)
for m in tub.data.materials:
    n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
    if m.name == "Painted":
        q = m.copy()
        q.name = "Car paint"
        n = next(w for w in q.node_tree.nodes if w.type == "BSDF_PRINCIPLED")
        n.inputs["Roughness"].default_value, n.inputs["Coat Weight"].default_value = 0.35, 0.5
        tub.data.materials[list(tub.data.materials).index(m)] = q

# the riders look ahead: turned round, a little lean back
back_ = Matrix.Rotation(math.pi, 4, "Z")
kid = lk.Kid("You", 3)
kid.aim("Chest", (0.03, 1, -0.10)); kid.aim("Head", (0.04, 1, -0.02))
kid.arm("L", (0.86, 0.42, 0.25), (0.62, 0.95, 0.45))            # (L: on our left once turned)
kid.arm("R", (-0.55, 0.78, 0.30), (-0.30, 1.0, 0.25))
kid.stand(frame(CAR, -0.42, -0.05, 0.17 + 0.10) @ Matrix.Rotation(math.radians(9), 4, "X") @ Matrix.Rotation(math.radians(-7), 4, "Y") @ back_ @ Matrix.Scale(1.04, 4))
d = lk.Dino("Cheer", 12)
d.aim("UpperArm.L", (0.55, 0.80, 0.25)); d.aim("Hand.L", (0.35, 1.0, 0.25)); d.aim("UpperArm.R", (-0.70, 0.66, 0.25)); d.aim("Hand.R", (-0.45, 0.95, 0.25))
d.stand(frame(CAR, 0.42, 0.02, 0.17 + 0.22) @ Matrix.Rotation(math.radians(9), 4, "X") @ Matrix.Rotation(math.radians(5), 4, "Y") @ back_ @ Matrix.Scale(0.70, 4))


# ------------------------------------------------------------------------------------------------ what comes at you

def rope(a, b, r=0.012):
    p = Cage("String")
    m = (V(a) + V(b)) / 2 + V((0.05, 0, 0))
    p.tube([tuple(vk.back(V(q))) for q in (a, m, b)], r, "Cream", around=5, caps=False)
    return p.finish(1)


BALL = {c: lk.balloon(c) for c in (CORAL, SKY, SUN, "#7BD06A")}
for o in BALL.values():
    o.location = (0, 0, -400)


def balloon(c, s, x, z, size=0.30, lean=0.0):
    q = frame(s, x, 0, z).translation
    o = bpy.data.objects.new("Balloon", BALL[c].data)
    m = o.modifiers.new("Subdivision", "SUBSURF")
    m.levels = m.render_levels = 1
    bpy.context.scene.collection.objects.link(o)
    at(o, *q, size=size / 1.0, lean=lean)
    rope(q, q + V((0.10, 0.12, -1.25 * size / 0.30)))


def popped(c, s, x, z, size=0.30):
    """Just burst: rags of rubber flying off, short white strokes."""
    q = frame(s, x, 0, z).translation + V((0, 0, size * 1.2))
    p = Cage("Rags")
    r = random.Random(3)
    for k in range(8):
        a = TAU * k / 8 + r.uniform(-0.18, 0.18)
        far = size * r.uniform(0.70, 1.05)
        d = V((math.cos(a), math.sin(a), 0))
        t = V((-d.y, d.x, 0))
        m = vk.back(q) + d * far
        l, w, bow = size * r.uniform(0.40, 0.75), size * r.uniform(0.16, 0.34), r.uniform(-0.9, 0.9)
        rows = []
        for v, k1 in ((0.0, 0.02), (0.18, 0.55), (0.42, 1.0), (0.66, 0.72), (0.86, 0.42), (1.0, 0.03)):      # (a scrap: broad in its middle, its ends torn to points, curled)
            o = m + d * l * v + t * (bow * w * 2.2 * v * v)
            rows.append([tuple(o + t * (w * k1 * u) + V((0, 0, 1)) * (0.10 * size * (1 - u * u) + side * 0.008)) for u, side in ((-1, 0), (0, 1), (1, 0), (0, -1))])
        p.rows(rows, paint=lambda q, n, i, j: mix(c, "#FFFFFF", 0.06 + 0.16 * n.y))
    p.finish(1)
    p = Cage("Strokes")
    for k in range(11):
        a = TAU * (k + 0.5) / 11 + 0.02
        d = V((math.cos(a), math.sin(a), 0))
        m = vk.back(q) + V((0, 0, 0.1))
        p.tube([tuple(m + d * size * 1.55), tuple(m + d * size * 1.68), tuple(m + d * size * (2.25 if k % 2 else 2.0))], [0.014, 0.036, 0.004], "White", around=6)
    p.finish(1)


hand = kid.where("Hand.L")
F = frame(CAR).inverted() @ hand
print("SEEN hand in the car's frame", [round(v, 2) for v in F])
popped(CORAL, CAR + F.y + 0.30, F.x - 0.10, F.z - 0.25, 0.38)
for c, ds, x, z in ((SKY, 2.3, 1.95, 1.20), (CORAL, 4.6, 2.55, 1.25), ("#7BD06A", 5.2, -1.62, 1.60), (SKY, 8.0, -1.66, 1.55), (CORAL, 15.0, -1.4, 1.6), (SKY, 15.0, 1.4, 1.6), (SUN, 18, 1.4, 1.6)):
    balloon(c, CAR + ds, x, z, 0.32, lean=rnd.uniform(-7, 7))


def gate(s, colour):
    """A painted board with the riders' shape cut out of it."""
    holes = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "gate_shape.json")))
    cu = bpy.data.curves.new("Gate", "CURVE")
    cu.dimensions, cu.fill_mode, cu.extrude, cu.bevel_depth, cu.bevel_resolution = "2D", "BOTH", 0.07, 0.035, 2

    def line(pts):
        sp = cu.splines.new("POLY")
        sp.points.add(len(pts) - 1)
        for q, (x, y) in zip(sp.points, pts):
            q.co = (x, y, 0, 1)
        sp.use_cyclic_u = True
    w, h, r = 2.85, 3.35, 0.60
    frame_ = [(w - r + r * math.cos(t), h - r + r * math.sin(t)) for t in np.linspace(0, math.pi / 2, 10)] + [(-w + r + r * math.cos(t), h - r + r * math.sin(t)) for t in np.linspace(math.pi / 2, math.pi, 10)] + [(-w, 0.05), (w, 0.05)]
    line(frame_)
    for q in holes:
        line([(x, max(0.13, y)) for x, y in q])
    o = bpy.data.objects.new("Gate", cu)
    bpy.context.scene.collection.objects.link(o)
    m = vk.material(colour).copy()
    m.name = "Gate board"
    cu.materials.append(m)
    M = frame(s, z=-0.10) @ Matrix.Rotation(math.pi / 2, 4, "X")
    o.matrix_world = M
    # its rim round the shape in cream, in front of the board; and round the board
    for q, t in [(holes[0], 0.055), ([(x * 0.955, y - (0.10 if y > 1 else -0.12)) for x, y in frame_], 0.035)]:
        c2 = bpy.data.curves.new("Rim", "CURVE")
        c2.dimensions, c2.bevel_depth, c2.bevel_resolution = "3D", t, 3
        sp = c2.splines.new("POLY")
        sp.points.add(len(q) - 1)
        for a, (x, y) in zip(sp.points, q):
            a.co = (x, max(0.13, y), 0.10, 1)
        sp.use_cyclic_u = True
        c2.materials.append(vk.material("Cream"))
        k = bpy.data.objects.new("Rim", c2)
        bpy.context.scene.collection.objects.link(k)
        k.matrix_world = M
    # two posts beside the ride that hold it
    c, a, t, u = on(s)
    p = Cage("Gate posts")
    for d in (-1, 1):
        b = c + a * d * 2.6
        p.tube([tuple(vk.back(V((b.x, b.y, float(land(b.x, b.y)) - 0.5)))), tuple(vk.back(b + u * 0.25))], 0.13, around=10, paint=lambda q, n, i, j: mix("#C9BCDD", "#FFFFFF", ease(0.35 - 0.5 * n.x + 0.25 * n.y)))
    p.finish(0)


gate(CAR + 12.5, "Sun")


# ------------------------------------------------------------------------------------------------ the fair below

def g(x, y):
    return float(land(x, y))


import fair
from fair import carousel, tent, wheel  # noqa: E402
fair.g = g

wheel(33, 72, -24)
carousel(-15.5, 33.0, 0.92)
tent(-3.5, 45.5, 3.4, 3.8, SUN, 10)
tent(4.0, 71.5, 5.4, 6.2, CORAL, 0, CREAM, 2.8)
tent(-22.5, 64.5, 3.4, 3.8, SKY, 14)
tent(14.5, 50.0, 3.0, 3.4, TEAL, -12)
tent(-31.0, 45.5, 3.2, 3.6, CORAL, 24)

# trees and flowers: thick on the hill at the sides, single ones between the tents, palms at the shore
P0 = [on(s)[0] for s in np.arange(0, L[-1], 1.5)]


def free(x, y, r, tall=6.0):
    z = g(x, y)
    for q in P0:
        if math.hypot(q.x - x, q.y - y) < r + 1.5 and q.z < z + tall + 1.0:
            return False
    return True


FAIR = [(33, 72, 9), (-15.5, 33, 7.5), (-3.5, 45.5, 5), (4, 71.5, 7.5), (-22.5, 64.5, 5), (14.5, 50, 4.6), (-31, 45.5, 5)]
count = 0
for i in range(900):
    x, y = rnd.uniform(-85, 85), rnd.uniform(4, 94)
    if g(x, y) < 1.4 or any(math.hypot(x - a, y - b) < r for a, b, r in FAIR) or path_far(np.array(x), np.array(y)) < 3.0:
        continue
    side = smooth(12, 40, abs(x)) * 0.85 + 0.10
    if (y < 31 and -24 < x < 9) or rnd.random() > side or not free(x, y, 2.6, 7):
        continue
    if any(math.hypot(x - a, y - b) < 3.2 for a, b in PLACED) if "PLACED" in globals() else False:
        continue
    globals().setdefault("PLACED", []).append((x, y))
    s = rnd.uniform(0.75, 1.25)
    if y > 80 or rnd.random() < 0.10:
        grow(rnd.choice(("Palm", "PalmTall")), x, y, g(x, y) - 0.1, rnd.uniform(0, 360), s * 1.05)
    elif rnd.random() < 0.85:
        grow("TreeRound", x, y, g(x, y) - 0.15, rnd.uniform(0, 360), s)
    else:
        grow("Bush", x, y, g(x, y) - 0.1, rnd.uniform(0, 360), s * 1.5)
    count += 1
for i in range(260):
    x, y = rnd.uniform(-34, 38), rnd.uniform(6, 82)
    d = float(path_far(np.array(x), np.array(y)))
    if any(math.hypot(x - a, y - b) < r * 0.8 for a, b, r in FAIR) or d < 2.4 or (d > 7 and rnd.random() < 0.75):
        continue
    grow(rnd.choice(("FlowerBed", "BushFlower", "Bush", "FlowersA", "GrassTall")), x, y, g(x, y) - 0.05, rnd.uniform(0, 360), rnd.uniform(1.0, 1.7))
for i in range(420):
    x, y = rnd.uniform(-20, 22), rnd.uniform(1.5, 27)
    if math.hypot(x + 15.5, y - 33) < 8 or abs(x) < 1.5 or 0.5 + 0.5 * lk.cloudy(x * 0.32, y * 0.32, 5) < rnd.uniform(0.25, 0.95):
        continue
    grow(rnd.choice(("Tuft", "Tuft", "GrassTall", "FlowersA", "FlowersB")), x, y, g(x, y) - 0.03, rnd.uniform(0, 360), rnd.uniform(0.7, 1.15))
print("NOTE trees", count)

# people on the paths
import beach  # noqa: E402
W = [beach.watcher(i, stands=True) for i in range(9)]
for o in W:
    o.location = (0, 0, -300)
k = 0
for i in range(400):
    x, y = rnd.uniform(-30, 34), rnd.uniform(30, 92)
    if path_far(np.array(x), np.array(y)) < 1.4 and k < 44:
        lk.twin(W[k % 9], x, y, g(x, y), rnd.uniform(0, 360), 1.25)
        k += 1
for x, y, s, c, t in ((-34, 150, 2.4, CORAL, 20), (6, 190, 2.6, SUN, -15), (62, 165, 2.4, "#FFFFFF", 10), (-90, 230, 2.6, SKY, 0)):
    at(beach.boat("Boat", c, "Cream", 1.0), x, y, 0.1, t, s)
for n, x, y, z, s, t in (("Cloud0", -300, 900, 250, 9.5, 8), ("Cloud1", 60, 1000, 330, 9.0, 0), ("Cloud2", 430, 950, 270, 9.5, -6), ("Cloud1", -560, 1000, 380, 9, 10)):
    grow(n, x, y, z, t, s)
for m in bpy.data.materials:
    if m.name.startswith("Cloud") or m.name == "Painted":
        pass

lk.world([(0.0, "#F3FAF6"), (0.10, "#C9ECF8"), (0.32, "#79C8F4"), (0.75, "#3C97E4")], 0.95)
lk.sun((-0.55, -0.42, 0.72), 4.3, "#FFE6BE", 1.5)
lk.haze("#CDEAF4", 45, 900, 0.80)

c, a, t, u = on(CAR)
eye = c - t * 4.25 + V((0.0, 0, 1)) * 2.75 + a * 0.02
look = c + t * 7.0 + V((0, 0, 1)) * 1.75 + a * 0.22
lk.camera(eye, look, 50)
lk.shoot(args[0], opt("--samples", 48), opt("--part", 0.5), exposure=0.05)
