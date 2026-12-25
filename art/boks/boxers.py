"""Boks!'s boxers (2026-12-25): everybody of one plain build: a big head, a shirt, wide shorts, boots, no arms, two big gloves. They differ by hair, skin,
colours and a face. MADE TO BE CHANGED BY HAND: this makes art/boks/boxers.blend once (never over one that is there, unless --again); from then on the
.blend is the original (README.md).

Every part is an ordinary object with its origin at its joint; the second word of its name says what the game moves it with: Head, Body, Hips, Thigh.L,
Shin.L, Shoe.L, Glove.L (and .R). Metres, 1.46 m tall: the sole 0, the hips 0.58, the head's middle 1.18."""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

import kit
from kit import Piece, TAU, U, WHITE, give, smooth as S, stuff
from kit import rb

HERE = os.path.dirname(os.path.abspath(__file__))
BLEND = os.path.join(HERE, "boxers.blend")
HIPS, HEAD, TORSO, THIGH, SHIN, ANKLE, HEAD_SIZE = 0.58, 1.18, 0.36, 0.20, 0.20, 0.075, 1.13

SKIN = dict(fair="#F9D0B0", light="#F0BC94", tan="#DDA276", brown="#A56C49", dark="#7E4F36")
HAIR = dict(black="#2B2527", brown="#5E3C2A", light="#A9713E", blond="#EBBE6B", red="#BE5A2E", grey="#C9C6CC")
CREAM = "#FFF4E0"
# name, skin, hair (piece, colour), shirt, trim, shorts, gloves, what else they wear, size
PEOPLE = [
    ("You", "light", "short", "brown", "#F4F6FA", "#F2564A", "#F2564A", "#F2443A", "band"),
    ("You2", "tan", "buns", "brown", "#F4F6FA", "#2F7FE8", "#2F7FE8", "#2A78EA", "band"),
    ("Arta", "fair", "long", "blond", "#F79AB8", CREAM, "#F4F6FA", "#F58BB0", None),
    ("Beni", "light", "bowl", "light", "#8CC152", CREAM, "#4E7F3A", "#6FB03C", None),
    ("Mira", "tan", "tail", "black", "#9B6FD6", CREAM, "#5B3A9C", "#8A5AD0", None),
    ("Dritan", "tan", "side", "black", "#F6A83A", CREAM, "#3C4A6E", "#F08A24", "belt1"),
    ("Sara", "light", "bob", "red", "#35BDB2", CREAM, "#F4F6FA", "#23A79C", None),
    ("Genti", "dark", "puff", "black", "#FFD04A", "#3C4A6E", "#3C4A6E", "#F4B81E", None),
    ("Lori", "fair", "spikes", "red", "#5B8DEF", CREAM, "#2F4B86", "#4A7BE0", None),
    ("Goni", "tan", "slick", "brown", "#3C4A6E", "#58C4F0", "#F4F6FA", "#33416A", "belt2"),
    ("Elira", "brown", "buns", "black", "#F2795C", CREAM, "#8C3B4A", "#E8623F", None),
    ("Toni", "light", "short", "black", "#4FB286", "#FFD04A", "#2A2E44", "#2F9E70", "band"),
    ("Kampioni", "tan", "slick", "black", "#34344A", "#F2564A", "#34344A", "#3A3A52", "beard"),
    ("Mbreti", "light", "king", "grey", "#6E3FC0", "#FFC93C", "#F4F6FA", "#6A35C2", "belt3"),
]


# ---- hair (round a head whose middle is the origin)

def bowl():
    p = Piece("bowl")

    def edge(a):
        f = rb.front(a, 1.15)
        return f * 0.100 + (1 - f) * (-0.045 - 0.02 * S(2.0, 2.8, abs(a)))
    rb.shell(p, edge, lambda a, t: 0.034 + 0.016 * S(0.2, 0.9, t), cols=56, rows=11)
    return p.finish(sharp=70)


def bob():
    p = Piece("bob")

    def edge(a):
        f = rb.front(a, 1.12)
        return f * (0.105 + 0.030 * S(-0.5, 0.6, a)) + (1 - f) * (-0.045 - 0.02 * S(2.0, 2.8, abs(a)))
    rb.shell(p, edge, lambda a, t: 0.032 + 0.022 * S(0.2, 0.9, t), lambda a: (1 - rb.front(a, 1.12)) * 0.085, lambda a: 0.012 * (1 - rb.front(a, 1.1)), cols=60, rows=10, down=4)
    return p.finish(sharp=70)


def long_():
    p = Piece("long")

    def edge(a):
        f = rb.front(a, 1.06)
        return f * (0.128 - 0.030 * S(0.0, 0.9, abs(a))) + (1 - f) * -0.02
    rb.shell(p, edge, lambda a, t: 0.030 + 0.016 * S(0.1, 0.8, t) * (1 - 0.4 * rb.front(a, 0.9)), lambda a: (1 - rb.front(a, 1.12)) * (0.205 + 0.012 * math.cos(3 * a)), lambda a: 0.030 * (1 - rb.front(a, 1.1)), cols=64, rows=10, down=6)
    return p.finish(sharp=70)


def buns():
    p = Piece("buns")

    def edge(a):
        f = rb.front(a, 1.14)
        return f * (0.148 - 0.045 * S(0.0, 0.95, abs(a))) + (1 - f) * (-0.02 - 0.05 * S(2.0, 2.9, abs(a)))
    rb.shell(p, edge, lambda a, t: 0.022 + 0.014 * S(0.02, 0.5, abs(a)) * (1 - 0.5 * t), cols=56, rows=10)
    for s in (-1, 1):
        p.egg((s * 0.146, 0.196, -0.075), (0.074, 0.072, 0.072), WHITE, around=18, along=12)
    return p.finish(sharp=60)


def puff():
    """A big soft round head of hair."""
    p = Piece("puff")

    def edge(a):
        f = rb.front(a, 1.08)
        return f * 0.118 + (1 - f) * (-0.075 - 0.03 * S(2.0, 2.9, abs(a)))
    rb.shell(p, edge, lambda a, t: 0.098 - 0.030 * S(0.75, 1.0, t) - 0.026 * rb.front(a, 1.1) * t + 0.0085 * math.sin(7 * a + 5 * t) * math.sin(3.2 * math.pi * t + 0.6) * S(0.05, 0.25, t), cols=64, rows=14)
    return p.finish(sharp=70)


def king():
    """Bald but for two soft tufts over the ears, and a small gold crown."""
    p = Piece("king")
    for s in (-1, 1):
        for a, y, r in ((1.42, 0.050, 0.034), (1.66, 0.030, 0.044), (1.92, 0.012, 0.048), (2.20, -0.008, 0.046), (2.48, -0.024, 0.042)):
            x, yy, z = rb.head_point(s * a, rb.v_at(y), 0.004)
            p.egg((x, yy, z), (r, r * 0.92, r), WHITE, around=14, along=10)
    x, yy, z = rb.head_point(math.pi, rb.v_at(-0.030), 0.004)
    p.egg((x, yy, z), (0.052, 0.040, 0.034), WHITE, around=14, along=10)
    n = 40
    wave = lambda j: rb.wave(j / n, 5) ** 0.85
    r = lambda t: 0.140 + 0.018 * t
    row = lambda y, q, up=0.0: [(r(y) * q * math.sin(TAU * j / n), 0.150 + y * 0.16 + up * wave(j), r(y) * q * 0.95 * math.cos(TAU * j / n) - 0.005) for j in range(n)]
    p.grid([row(0, 0.98), row(0.02, 1.02), row(0.20, 1.02), row(0.24, 1.0), row(0.34, 1.0, 0.075)], WHITE, around=True, out=(0, 0.19, -0.005))
    p.grid([row(0.34, 1.0, 0.075), row(0.34, 0.95, 0.073), row(0.1, 0.94)], WHITE, around=True, out=lambda m: -(m - U((0, m.z, -0.005))))
    for j in range(5):
        a = TAU * (j + 0.5) / 5
        q = r(0.34)
        p.egg((q * math.sin(a), 0.150 + 0.34 * 0.16 + 0.082, q * 0.95 * math.cos(a) - 0.005), (0.018, 0.018, 0.018), WHITE, around=12, along=8)
    return p.finish(sharp=50)


def spikes():
    """Short at the sides, soft tufts on top."""
    p = Piece("spikes")

    def edge(a):
        f = rb.front(a, 1.2)
        return f * 0.135 + (1 - f) * (-0.030 - 0.04 * S(2.0, 2.9, abs(a)))
    rb.shell(p, edge, lambda a, t: 0.020 + 0.012 * (1 - t), cols=52, rows=9)
    for v, count, length, lean, behind in [(0.33, 5, 0.105, 0.42, False), (0.20, 5, 0.130, 0.16, False), (0.085, 4, 0.130, -0.12, None), (0.20, 4, 0.115, -0.45, True)]:
        for i in range(count):
            u = (i + 0.5) / count * 2 - 1
            a = u * 1.05 if behind is False else u * math.pi if behind is None else math.pi + u * 0.95
            base = Vector(rb.head_point(a, v, 0.004))
            n = Vector((base.x / rb.HEAD_W ** 2, base.y / 0.23 ** 2, base.z / rb.HEAD_D ** 2)).normalized()
            rb.spike(p, base, (n + Vector((0.10, 0.55, lean))).normalized(), 0.064, length * (1 - 0.18 * abs(u)))
    return p.finish(sharp=70)


HAIRS = dict(short=rb.hair_short, side=rb.hair_side, tail=rb.hair_tail, slick=rb.hair_slick, king=king, bowl=bowl, bob=bob, long=long_, buns=buns, puff=puff, spikes=spikes)


def ring_at(y, grow, n=48):
    """Round the head at a height, that far off it (both may change with the angle from the nose)."""
    of = lambda f, j: f(TAU * j / n - (TAU if j > n / 2 else 0)) if callable(f) else f
    return [rb.head_point(TAU * j / n, rb.v_at(of(y, j)), of(grow, j)) for j in range(n)]


def headband(hair):
    """A ribbon round the hair, as thick as that is there."""
    p = Piece("band")
    lo = lambda a: 0.088 - 0.034 * S(0.8, 2.6, abs(a))
    thick = {"short": lambda a: 0.030 + 0.022 * rb.front(a, 1.25), "buns": lambda a: 0.026 + 0.012 * S(0.1, 0.6, abs(a))}[hair]
    g = lambda more: lambda a: thick(a) + more
    rows = [ring_at(lambda a: lo(a) - 0.002, g(-0.014)), ring_at(lo, g(0.004)), ring_at(lambda a: lo(a) + 0.021, g(0.008)), ring_at(lambda a: lo(a) + 0.042, g(0.004)), ring_at(lambda a: lo(a) + 0.044, g(-0.016))]
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((q.x, q.y, 0)))
    return p.finish(sharp=60)


# ---- the body, each part from its own joint

def loft(p, prof, n=28, at=(0, 0), out=None, squarer=1.0):
    rows = []
    for q in prof:
        row = []
        for j in range(n):
            c, s = math.cos(TAU * j / n), math.sin(TAU * j / n)
            c, s = math.copysign(abs(c) ** squarer, c), math.copysign(abs(s) ** squarer, s)
            row.append((at[0] + q[1] * c, q[0], at[1] + (q[3] if len(q) > 3 else 0) + q[2] * s))
        rows.append(row)
    mid = U((at[0], 0, at[1]))
    return p.grid(rows, WHITE, around=True, out=out or (lambda m: Vector((m.x - mid.x, m.y - mid.y, 0.0))))


def shirt():
    """A soft barrel of a body, a broad stripe round the chest: (0 the shirt, 1 its trim)."""
    p = Piece("shirt")
    loft(p, [(-0.060, 0.120, 0.094), (-0.064, 0.150, 0.120), (-0.02, 0.152, 0.122), (0.04, 0.151, 0.122), (0.095, 0.1515, 0.1215), (0.128, 0.152, 0.1205), (0.178, 0.1505, 0.1175), (0.215, 0.146, 0.113), (0.250, 0.137, 0.106), (0.282, 0.122, 0.096), (0.306, 0.104, 0.085), (0.324, 0.084, 0.073), (0.333, 0.068, 0.062)], 32)
    return p.finish(sharp=60)


STRIPE = lambda c, n: 1 if 0.126 < c.y < 0.180 else 0


def collar():
    p = Piece("collar")
    loft(p, [(0.318, 0.083, 0.072), (0.330, 0.081, 0.071), (0.341, 0.073, 0.065), (0.342, 0.062, 0.056), (0.330, 0.054, 0.050)], 28)
    return p.finish(sharp=60)


def neck():
    p = Piece("neck")
    loft(p, [(0.310, 0.050, 0.048), (0.36, 0.047, 0.046), (0.42, 0.047, 0.046)], 18)
    return p.finish()


def hips():
    """The shorts' top: a broad band (1), down to where the legs part."""
    p = Piece("hips")
    loft(p, [(0.010, 0.146, 0.118), (0.014, 0.158, 0.129), (-0.008, 0.1605, 0.1315), (-0.036, 0.1610, 0.1320), (-0.040, 0.1600, 0.1310), (-0.075, 0.166, 0.131), (-0.110, 0.168, 0.127), (-0.140, 0.160, 0.114), (-0.163, 0.120, 0.082), (-0.175, 0.010, 0.010)], 32, out=rb.k_mid((0, -0.03, 0)))
    return p.finish(sharp=50)


def thigh(side):
    """One wide leg of the shorts: its hem (1), and a stripe down its side (1)."""
    p = Piece("thigh")
    n = 28
    prof = [(0.060, 0.050, 0.070), (0.045, 0.074, 0.106), (0.015, 0.086, 0.122), (-0.03, 0.091, 0.124), (-0.08, 0.096, 0.122), (-0.14, 0.103, 0.121), (-0.178, 0.1075, 0.1215), (-0.180, 0.1085, 0.1225), (-0.205, 0.1100, 0.1240), (-0.209, 0.108, 0.122)]
    rows = [[(r * math.cos(TAU * (j + 0.5) / n), y, rz * math.sin(TAU * (j + 0.5) / n)) for j in range(n)] for y, r, rz in prof]
    p.grid(rows, WHITE, around=True, out=lambda m: Vector((m.x, m.y, 0.0)))
    p.lathe([(-0.209, 0.108), (-0.200, 0.098), (-0.10, 0.050)], WHITE, around=n, inside=True, squash=1.12)
    return p.finish(sharp=50)


def thigh_rule(side):
    return lambda c, n: 1 if c.y < -0.179 or abs(math.degrees(math.atan2(c.z, c.x * side))) < 15 and c.y < 0.03 and math.hypot(c.x, c.z) > 0.08 and c.y > -0.2095 else 0


def shin():
    """A bare knee, a white sock (1), the boot's shaft (2)."""
    p = Piece("shin")
    p.lathe([(0.035, 0.028), (0.010, 0.041), (-0.03, 0.0435), (-0.066, 0.0420), (-0.070, 0.0480), (-0.095, 0.0490), (-0.099, 0.0540), (-0.115, 0.0560), (-0.15, 0.0545), (-0.19, 0.0540), (-0.225, 0.050)], WHITE, around=20)
    return p.finish(sharp=50)


SHIN_RULE = lambda c, n: 0 if c.y > -0.068 else 1 if c.y > -0.097 else 2


def shoe():
    """A boxing boot: round, a thick pale sole (1) with its edge standing out."""
    p = Piece("shoe")
    n, m = 26, 14
    rows = []
    for i in range(m + 1):
        v = math.pi * i / m
        row = []
        for j in range(n):
            u = TAU * j / n
            x, y, z = math.cos(u) * math.sin(v), math.cos(v), math.sin(u) * math.sin(v)
            w = 0.071 * (1 + 0.12 * max(0, z)) * (1 - 0.14 * max(0, -z))
            row.append((x * w, max(-0.030, y * (0.076 if z < 0 else 0.076 - 0.022 * z * z)), z * 0.116 + 0.040))
        rows.append(row)
    p.grid(rows, WHITE, around=True, out=(0, 0, 0.042))
    upper = p.finish(sharp=60)
    q = Piece("sole")

    def outline(y, g):
        row = []
        for j in range(n):
            u = TAU * j / n
            z = math.sin(u)
            w = 0.071 * (1 + 0.12 * max(0, z)) * (1 - 0.14 * max(0, -z))
            row.append((math.cos(u) * (w + g), y, z * (0.116 + g) + 0.040))
        return row
    q.grid([outline(-0.020, -0.012), outline(-0.022, 0.004), outline(-0.027, 0.007), outline(-0.044, 0.007), outline(-0.050, 0.002)], WHITE, around=True, out=lambda c: Vector((c.x, c.y + 0.040, 0)), cap1=True)
    return upper, q.finish(sharp=50)


def glove(side):
    """The fist along +z, the back of the hand up, the thumb on its inner side; the origin in the middle of the fist. A round mitt, plain; a wide strap (1)
    round the wrist, a soft cuff."""
    inner = -side
    lumps = [((0, 0.012, 0.004), (0.126, 0.108, 0.150), (2, 0, 0)), ((0, 0.000, 0.058), (0.128, 0.110, 0.108), (10, 0, 0)), ((0, -0.052, 0.058), (0.108, 0.068, 0.086), (24, 0, 0)),
             ((0, -0.010, -0.062), (0.104, 0.090, 0.100), (0, 0, 0)), ((0, 0.0, -0.120), (0.082, 0.078, 0.070), (0, 0, 0))]
    thumb = [((inner * 0.116, -0.004, -0.030), (0.048, 0.052, 0.082), (0, -inner * 16, 0)), ((inner * 0.122, -0.020, 0.046), (0.046, 0.047, 0.060), (10, inner * 14, 0))]

    def clay(parts, voxel, smooth):
        q = Piece("clay")
        for at, r, (ax, ay, az) in parts:
            turn = Matrix.Rotation(math.radians(az), 3, "Z") @ Matrix.Rotation(math.radians(ay), 3, "Y") @ Matrix.Rotation(math.radians(ax), 3, "X")
            q.egg(at, r, WHITE, turn, around=32, along=20)
        ob = q.finish()
        r = ob.modifiers.new("r", "REMESH")
        r.mode, r.voxel_size = "VOXEL", voxel
        s = ob.modifiers.new("s", "SMOOTH")
        s.factor, s.iterations = 0.5, smooth
        return rb.bake(ob)
    q = Piece("both")
    for me in (clay(lumps, 0.006, 22), clay(thumb, 0.005, 12)):
        q.bm.from_mesh(me)
    ob = q.finish()
    r = ob.modifiers.new("r", "REMESH")
    r.mode, r.voxel_size = "VOXEL", 0.0055
    s = ob.modifiers.new("s", "SMOOTH")
    s.factor, s.iterations = 0.5, 8
    fine = rb.bake(ob, keep=True)
    low = fine.copy()
    low.data = fine.data.copy()
    bpy.context.scene.collection.objects.link(low)
    d = low.modifiers.new("d", "DECIMATE")
    d.ratio = 1500 / max(1, sum(len(f.vertices) - 2 for f in low.data.polygons))
    body = rb.bake(low, keep=True)
    body.data.shade_smooth()
    t = body.modifiers.new("n", "DATA_TRANSFER")
    t.object, t.use_loop_data, t.data_types_loops, t.loop_mapping = fine, True, {"CUSTOM_NORMAL"}, "POLYINTERP_NEAREST"
    body = rb.bake(body, keep=True)
    bpy.data.objects.remove(fine, do_unlink=True)
    c = Piece("cuff")
    c.lathe([(-0.128, 0.076), (-0.150, 0.083), (-0.156, 0.0835), (-0.205, 0.0890), (-0.222, 0.0905), (-0.231, 0.0870), (-0.229, 0.0790), (-0.180, 0.066), (-0.150, 0.0005)], WHITE, around=30, axis="z")
    w = Piece("strap")
    w.lathe([(-0.148, 0.082), (-0.150, 0.0915), (-0.156, 0.0935), (-0.190, 0.0965), (-0.196, 0.0950), (-0.198, 0.086)], WHITE, around=30, axis="z")
    return body, c.finish(sharp=60), w.finish(sharp=50)


def belt(colour_name):
    """A champion's belt over the shorts' band, a round plate before the belly."""
    p = Piece("belt")
    loft(p, [(0.030, 0.158, 0.129), (0.028, 0.1675, 0.1385), (0.0, 0.1695, 0.1405), (-0.036, 0.1695, 0.1405), (-0.040, 0.160, 0.131)], 32)
    q = Piece("plate")
    for z, r in ((0.134, 0.056),):
        rows = []
        for d, g in ((0.0, 1.0), (0.012, 1.0), (0.017, 0.93), (0.017, 0.78), (0.012, 0.74), (0.013, 0.40), (0.018, 0.0005)):
            rows.append([(math.cos(TAU * j / 28) * r * g, -0.004 + math.sin(TAU * j / 28) * r * g, z + d) for j in range(28)])
        q.grid(rows, WHITE, around=True, out=(0, 0, z - 0.1))
    return p.finish(sharp=50), q.finish(sharp=35)


GOLD = {"belt1": "#D98A4A", "belt2": "#DCE2EC", "belt3": "#FFC93C"}


def move(ob, m):
    ob.data.transform(m)
    return ob


def person(who, at=(0, 0, 0)):
    """All parts of one, as objects at their joints, in a collection of their name."""
    name, skin, hair, hair_c, shirt_c, trim, shorts, gloves, extra = who
    row = [q[0] for q in PEOPLE].index(name)
    of = lambda word, colour, **kw: stuff(f"{name} {word}", colour, **kw)
    sk = of("Skin", SKIN[skin], rough=0.62, spec=0.25)
    face = face_stuff(f"{name} Face", SKIN[skin])
    hr = of("Hair", HAIR[hair_c], rough=0.5, spec=0.3)
    sh, tr, st = of("Shirt", shirt_c, rough=0.85, spec=0.15, sheen=0.3), of("Trim", trim, rough=0.8, spec=0.15), of("Shorts", shorts, rough=0.7, spec=0.2, sheen=0.3)
    gl, strap = of("Glove", gloves, rough=0.42, spec=0.4, coat=0.25), of("Strap", CREAM if name not in ("You", "You2") else "#FFFFFF", rough=0.7)
    boot, sole, sock = of("Boot", gloves if name not in ("Arta",) else "#F58BB0", rough=0.55), of("Sole", "#F7F1E6", rough=0.8), of("Sock", "#FBF7EF", rough=0.9)
    made = []

    def put(ob, joint, word):
        ob.name = f"{name} {word}"
        ob.data.name = ob.name
        ob.location = U((at[0] + joint[0], at[1] + joint[1], at[2] + joint[2]))
        made.append(ob)
        return ob
    big = Matrix.Scale(HEAD_SIZE, 4)
    h = rb.head()
    layer = h.data.uv_layers["UVMap"]
    for q in layer.data:  # (0, 0) = the skin alone: ears, nose
        u, v = q.uv
        q.uv = ((0.004 + u * 0.992) / 8, 1 - (row + 1 - (0.004 + v * 0.992)) / 16) if (u, v) != (0.0, 0.0) else (0.0005, 1 - (row + 0.999) / 16)
    put(give(move(h, big), face), (0, HEAD, 0), "Head")
    hh = HAIRS[hair]()
    gold = of("Gold", "#FFC93C", rough=0.25, metal=0.9)
    if hair == "king":
        give(hh, hr, gold, rule=lambda c, n: 1 if c.y > 0.130 else 0)
    elif hair == "tail":
        give(hh, hr, tr, rule=lambda c, n: 0)
    else:
        give(hh, hr)
    put(move(hh, big), (0, HEAD, 0), "Head hair")
    if extra == "band":
        put(give(move(headband(hair), big), of("Band", trim if name != "Toni" else "#FFD04A", rough=0.85)), (0, HEAD, 0), "Head band")
    put(give(shirt(), sh, tr, rule=STRIPE), (0, HIPS, 0), "Body")
    put(give(collar(), tr), (0, HIPS, 0), "Body collar")
    put(give(neck(), sk), (0, HIPS, 0), "Body neck")
    put(give(hips(), st, tr, rule=lambda c, n: 1 if c.y > -0.038 else 0), (0, HIPS, 0), "Hips")
    if extra in GOLD:
        b, plate = belt(extra)
        put(give(b, of("Belt", "#3A2A33" if extra != "belt2" else "#7A2F3A", rough=0.5)), (0, HIPS, 0), "Hips belt")
        put(give(plate, of("Plate", GOLD[extra], rough=0.28, metal=0.9)), (0, HIPS, 0), "Hips plate")
    for s, side in ((-1, ".L"), (1, ".R")):
        put(give(thigh(s), st, tr, rule=thigh_rule(s)), (s * 0.076, HIPS - 0.10, 0), "Thigh" + side)
        put(give(shin(), sk, sock, boot, rule=SHIN_RULE), (s * 0.098, HIPS - 0.29, 0), "Shin" + side)
        up, so = shoe()
        put(give(up, boot), (s * 0.110, 0.05, 0), "Shoe" + side)
        put(give(so, sole), (s * 0.110, 0.05, 0), "Shoe" + side + " sole")
        g, cuff, band = glove(s)
        x, y, z = s * 0.34, 0.80, 0.10
        put(give(g, gl), (x, y, z), "Glove" + side)
        put(give(cuff, gl), (x, y, z), "Glove" + side + " cuff")
        put(give(band, strap), (x, y, z), "Glove" + side + " strap")
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    for ob in made:
        for old in list(ob.users_collection):
            old.objects.unlink(ob)
        c.objects.link(ob)
        for extra_ in [a.name for a in ob.data.color_attributes]:
            ob.data.color_attributes.remove(ob.data.color_attributes[extra_])
        if "UV2" in ob.data.uv_layers:
            ob.data.uv_layers.remove(ob.data.uv_layers["UV2"])
    return made


def face_stuff(name, colour):
    """Skin, and the face's picture over it."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = stuff(name, colour, rough=0.62, spec=0.25)
    nt, n = m.node_tree, kit.node_of(m)
    im, mix = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeMix")
    im.image = bpy.data.images.load(kit.FACES, check_existing=True)
    im.location, mix.location, mix.data_type = (-620, 200), (-260, 260), "RGBA"
    mix.inputs[6].default_value = n.inputs["Base Color"].default_value
    nt.links.new(im.outputs[1], mix.inputs[0])
    nt.links.new(im.outputs[0], mix.inputs[7])
    nt.links.new(mix.outputs[2], n.inputs["Base Color"])
    return m
