"""Dueli!'s people (2026-12-23): plain, all of one build, on one skeleton: a round head with a painted face, a shirt, trousers, shoes, balls
for hands. They differ by their hair, face and colours only. MADE TO BE CHANGED BY HAND: this script makes art/blade/people.blend once
(it never writes over one that is there, unless --again); from then on the .blend is the original (README.md says how), and

    art/blade/run.sh --people --export      writes what is in people.blend into the game (BladePeople.fbx)
    art/blade/run.sh --people --preview     pictures of them (previews/people.png) and their portraits for the screen (portraits/)

Metres, 1.46 m tall, standing with their arms straight out: the hips 0.58 up, the shoulders 0.885, the head's middle 1.18."""
import math
import os
import random

import bpy
from mathutils import Matrix, Vector

import kit
from kit import Piece, WHITE, k, U
import boxers as b  # art/ring: the head's shape, the hair

HERE = os.path.dirname(os.path.abspath(__file__))
BLEND = os.path.join(HERE, "people.blend")
FACES = os.path.join(k.ART, "blade_faces.png")
ROWS = 12                                     # tools/blade/faces.py: a row a face, four looks across
HIP, SHOULDER, OUT, UPPER, FORE, HEAD, LEG = 0.58, 0.885, 0.118, 0.19, 0.19, 1.18, 0.076
S = b.k_smooth

SKIN = dict(fair="#F7CDAE", light="#EDB790", tan="#D69A6E", brown="#9A6544")
HAIR = dict(black="#2A2324", brown="#5B3A28", light="#A8703C", blond="#E3B661", red="#B3542B")
TROUSERS, SHOES, SOLE = "#4A5268", "#F4F5F7", "#FFFFFF"
SHOE = dict(Judge="#2F6FE4", Maks="#5B6272")      # (everybody else's are their shirt's colour)
TRIM = dict(Judge="#2F6FE4", Maks="#E9EDF2")      # (the edges of the shirt; everybody else's are white)
# name, skin, hair (piece, colour), shirt, the face's row
PEOPLE = [
    ("You", "light", "short", "brown", "#2F6FE4", 0),
    ("You2", "light", "tail", "brown", "#E8413C", 1),
    ("Ari", "fair", "bowl", "blond", "#F59A2E", 2),
    ("Bora", "light", "buns", "brown", "#F07FAE", 3),
    ("Niko", "tan", "side", "black", "#3FA95C", 4),
    ("Lea", "fair", "long", "red", "#F4C534", 5),
    ("Tomi", "brown", "puff", "black", "#2FB3B8", 6),
    ("Dea", "tan", "long", "black", "#8A5BD0", 7),
    ("Maks", "light", "spiky", "light", "#3A3F4D", 8),
    ("Judge", "light", "side", "brown", "#FFFFFF", 9),
]


# ---- hair: a thin cap that closes the head, and locks laid over it, each one a soft pointed tuft

def lock(p, way, wide, thick=0.026, tip=0.35, across=6, lift=None):
    """A tuft over the head. way: [(round, down)] as head_point has them (round it from the nose, down from the crown 0..1); wide: metres at its
    broadest; tip: where it begins to narrow (0..1); lift: how far off the head its end stands."""
    fine = b.curve([(a, v, 0.0) for a, v in way], 9)
    n = len(fine) - 1
    P = []
    for i, (a, v, _) in enumerate(fine):
        t = i / n
        g = 0.012 - 0.022 * S(0.16, 0.0, t) + (lift or 0.0) * t * t
        q, r = Vector(b.head_point(a, v, g)), Vector(b.head_point(a, v, g + 0.05))
        P.append((q, (r - q).normalized()))
    rows = []
    for i, (q, up) in enumerate(P):
        t = i / n
        ahead = (P[min(n, i + 1)][0] - P[max(0, i - 1)][0]).normalized()
        side = ahead.cross(up).normalized()
        w = wide * 0.5 * (0.22 + 0.78 * S(0.0, 0.30, t)) * (1.0 if t < tip else math.sqrt(max(0.0, 1 - ((t - tip) / (1 - tip)) ** 1.9)) + 0.02)
        h = thick * (0.45 + 0.55 * S(0.0, 0.35, t)) * (1 - 0.75 * S(0.70, 1.0, t))
        row = [q + side * (w * math.sin(math.pi * (j / across - 0.5))) + up * (h * math.cos(math.pi * (j / across - 0.5)) ** 0.8 if 0 < j < across else -0.004) for j in range(across + 1)]
        rows.append([tuple(c) for c in row])
    mid = sum((q for q, _ in P), Vector()) / len(P) - P[n // 2][1] * 0.10
    p.grid(rows, WHITE, out=tuple(mid))


def cap(p, edge, thick=0.014, cols=40, rows=8, **more):
    b.shell(p, edge, thick if callable(thick) else (lambda a, t: thick), cols=cols, rows=rows, **more)


def neat(f, back=-0.075, ear=0.075):
    """A hairline: over the brow `f`, round the ears, down to the neck."""
    def edge(a):
        k = b.front(a, 1.22)
        side = S(1.0, 1.35, abs(a)) * S(2.10, 1.72, abs(a))
        return f * k + (1 - k) * (back + ear * side) - 0.028 * S(2.3, 3.0, abs(a))
    return edge


def whorl(p, thick=0.020):
    """Where the locks begin: a small round cap over the crown."""
    p.grid([[b.head_point(2 * math.pi * j / 14, v, g) for j in range(14)] for v, g in ((0.004, thick), (0.045, thick), (0.085, thick - 0.003), (0.115, thick - 0.012), (0.12, -0.01))], WHITE, around=True, out=(0, 0, 0))


def crown(p, seed, back_low=0.66, wide=0.105, side=True, lift=0.016):
    """The locks everybody short-haired has: from the whorl at the back of the crown down to the neck in two rows, over the ears."""
    rnd = random.Random(seed)
    pi = math.pi
    # the lowest first: the neck and behind the ears
    for i in range(8):
        a = pi + (i - 3.5) * 0.36
        lock(p, [(a, 0.36), (a + 0.04, 0.50), (a + 0.05 * (1 if i % 2 else -1), back_low + rnd.uniform(-0.015, 0.02) - 0.045 * abs(i - 3.5) / 3.5)], wide * 0.92, 0.021, 0.45, lift=0.012)
    if side:
        for s in (-1, 1):
            for k, (a, v) in enumerate(((1.42, 0.50), (1.66, 0.515))):
                lock(p, [(s * (a + 0.16), 0.25), (s * (a + 0.08), 0.38), (s * a, v)], wide * 0.80, 0.020, 0.5, lift=0.006)
    # the upper ones over them
    for i in range(7):
        a = pi + (i - 3) * 0.47
        lock(p, [(pi + (i - 3) * 0.30, 0.10), (a, 0.28), (a + 0.07 * (-1 if i % 2 else 1), 0.47 + rnd.uniform(-0.02, 0.02))], wide * 1.12, 0.027, 0.42, lift=lift)


def short():
    """Yours: short, brushed over to one side in front."""
    p = Piece("short")
    cap(p, neat(0.128))
    crown(p, 3)
    whorl(p, 0.030)
    for i, (a0, a1, v1) in enumerate(((-0.95, -1.25, 0.395), (-0.55, -0.95, 0.375), (-0.10, -0.62, 0.350), (0.30, -0.22, 0.335), (0.62, 0.22, 0.330), (0.95, 0.66, 0.345), (1.20, 1.08, 0.390))):
        lock(p, [(math.copysign(1.5, a0) * 0.9 + 0.35, 0.07), ((a0 + 0.35) * 0.9, 0.20), (a1, v1)], 0.128, 0.034, 0.38, lift=0.020)
    return p.finish(sharp=60)


def side():
    """Parted on one side."""
    p = Piece("side")
    cap(p, neat(0.122))
    crown(p, 5)
    whorl(p, 0.026)
    for a0, a1, v1 in ((0.62, 1.18, 0.40), (0.50, 0.80, 0.355), (0.42, 0.40, 0.345), (0.36, 0.00, 0.352), (0.32, -0.42, 0.365), (0.28, -0.84, 0.385), (0.20, -1.22, 0.42)):
        lock(p, [(0.9, 0.06), (a0 * 0.85 + a1 * 0.15, 0.17), (a1, v1)], 0.135, 0.030, 0.45, lift=0.010)
    return p.finish(sharp=60)


def spiky():
    """Short, up in front."""
    p = Piece("spiky")
    cap(p, neat(0.140))
    crown(p, 9, wide=0.098, lift=0.030)
    whorl(p, 0.030)
    for i in range(6):
        a = (i - 2.5) * 0.42
        lock(p, [(a * 0.9, 0.34), (a * 0.75, 0.22), (a * 0.5 + 0.1, 0.10)], 0.115, 0.034, 0.30, lift=0.072)
    for i in range(5):
        a = math.pi + (i - 2) * 0.6
        lock(p, [(a, 0.30), (a, 0.16), (a * 0.9, 0.03)], 0.110, 0.028, 0.3, lift=0.045)
    return p.finish(sharp=60)


def bowl():
    """A round cut with a straight fringe."""
    p = Piece("bowl")
    whorl(p, 0.026)
    cap(p, lambda a: b.front(a, 1.12) * 0.094 + (1 - b.front(a, 1.12)) * (-0.050 - 0.02 * S(2.0, 2.8, abs(a))), 0.022)
    pi = math.pi
    for i in range(15):
        a = -pi + 2 * pi * (i + 0.5) / 15
        f = b.front(a, 1.15)
        v = 0.375 * f + (1 - f) * (0.575 + 0.02 * S(2.0, 2.8, abs(a)))
        lock(p, [(a * 0.96 + 0.25, 0.03), (a + 0.06, 0.20), (a, v)], 0.118, 0.026, 0.72, lift=0.012)
    return p.finish(sharp=60)


def drawn_back(p, f=0.128, strands=11, to=(math.pi, 0.30), low=0.60):
    """Combed back all round to one place."""
    cap(p, neat(f, back=-0.055, ear=0.055), 0.016)
    for i in range(strands):
        a = -math.pi * 0.80 + 1.60 * math.pi * i / (strands - 1)
        v = 0.335 * b.front(a, 1.2) + (1 - b.front(a, 1.2)) * (0.46 if abs(a) < 1.9 else low)
        s = 1 if a >= 0 else -1
        lock(p, [(a, v), (a * 0.80 + s * 0.42, (v + to[1]) * 0.44), (s * to[0] * 0.93, to[1])], 0.108, 0.021, 0.80)


def tail():
    """Up into a high tail."""
    p = Piece("tail")
    drawn_back(p)
    whorl(p, 0.024)
    for i in range(3):
        a = (i - 1) * 0.55
        lock(p, [(0.35, 0.10), (a * 0.8 + 0.12, 0.21), (a - 0.12, 0.352)], 0.120, 0.028, 0.42, lift=0.014)
    path = b.curve([(0, 0.150, -0.150), (0, 0.205, -0.225), (0, 0.175, -0.305), (0, 0.065, -0.345), (0.01, -0.070, -0.325), (0.03, -0.190, -0.265)], 16)
    n = len(path)
    for x, k, t0 in ((-0.026, 0.80, 0.0), (0.026, 0.80, 0.02), (0.0, 1.0, 0.0)):
        p.tube([(q[0] + x * (1 + 1.2 * i / n), q[1], q[2] - (0.012 if x == 0 else 0)) for i, q in enumerate(path)], [k * (0.020 + 0.040 * math.sin(math.pi * min(1, (i / (n - 1)) * 1.04) ** 0.75)) if i < n - 1 else 0.004 for i in range(n)], WHITE, around=10)
    return p.finish(sharp=60)


def buns():
    p = Piece("buns")
    pi = math.pi
    cap(p, neat(0.128, back=-0.055, ear=0.055), 0.016)
    for s in (-1, 1):      # combed from a parting to each side's bun
        for a, v in ((0.10, 0.340), (0.42, 0.345), (0.78, 0.37), (1.15, 0.43), (1.60, 0.475), (2.05, 0.52), (2.50, 0.58), (2.95, 0.60)):
            lock(p, [(s * a, v), (s * (a * 0.72 + 0.42), v * 0.66), (s * 1.62, 0.20)], 0.112, 0.022, 0.80)
        c = Vector((s * 0.150, 0.212, -0.045))
        p.egg(tuple(c), (0.066, 0.064, 0.066), WHITE, around=14, along=10)
        for k in range(3):   # wound round
            ax = Vector((s * 0.55, 0.80, -0.1)).normalized()
            q = b.ring(tuple(c + ax * (0.018 * k - 0.006)), 0.064 - 0.012 * k, ax, 14)
            p.tube(q, 0.016, WHITE, around=6, closed=True)
    return p.finish(sharp=60)


def long_():
    """To the shoulders, a soft fringe."""
    p = Piece("long")

    def edge(a):
        f = b.front(a, 1.02)
        return f * 0.110 + (1 - f) * -0.02
    b.shell(p, edge, lambda a, t: 0.022 + 0.014 * S(0.1, 0.8, t) * (1 - 0.4 * b.front(a, 0.9)), lambda a: (1 - b.front(a, 1.10)) * (0.200 + 0.012 * math.cos(a * 9)), lambda a: 0.020 * (1 - b.front(a, 1.1)) + 0.007 * math.cos(a * 9), cols=54, rows=8, down=5)
    pi = math.pi
    whorl(p, 0.034)
    for i in range(9):
        a = pi + (i - 4) * 0.42
        lock(p, [(pi + (i - 4) * 0.22, 0.05), (a, 0.24), (a + 0.03, 0.60)], 0.130, 0.032, 0.78, lift=0.020)
    for a, v in ((-0.86, 0.40), (-0.50, 0.368), (-0.14, 0.355), (0.22, 0.355), (0.58, 0.368), (0.92, 0.40)):
        lock(p, [(a * 0.4 + 0.15, 0.07), (a * 0.85 + 0.08, 0.20), (a, v)], 0.122, 0.030, 0.45, lift=0.012)
    return p.finish(sharp=60)


def puff():
    """A soft round cloud of curls."""
    p = Piece("puff")

    def edge(a):
        f = b.front(a, 1.10)
        return f * 0.115 + (1 - f) * (-0.070 - 0.03 * S(2.0, 2.9, abs(a)))
    cap(p, edge, 0.050)
    rnd = random.Random(4)
    n = 58
    for i in range(n):
        y = 1 - (i + 0.5) / n * 1.55
        a = i * 2.39996
        a = (a + math.pi) % (2 * math.pi) - math.pi
        v = math.acos(max(-1, min(1, y))) / math.pi
        q = b.head_point(a, v, 0.052)
        if q[1] < edge(a) + 0.012:
            continue
        p.egg(q, (rnd.uniform(0.046, 0.058),) * 3, WHITE, around=9, along=6)
    return p.finish(sharp=70)


HAIRS = dict(short=short, side=side, spiky=spiky, long=long_, tail=tail, puff=puff, bowl=bowl, buns=buns)


# ---- the body: every part a piece with its material and what it hangs on

def shirt():
    p = Piece("shirt")
    prof = [(-0.062, 0.120, 0.095), (-0.066, 0.152, 0.121), (-0.05, 0.157, 0.125), (0.0, 0.153, 0.122), (0.06, 0.146, 0.117), (0.13, 0.137, 0.111), (0.20, 0.129, 0.105), (0.265, 0.127, 0.099), (0.305, 0.121, 0.091),
            (0.334, 0.098, 0.078), (0.350, 0.064, 0.060), (0.356, 0.052, 0.050), (0.348, 0.044, 0.043)]
    n = 28
    rows = [[(rx * math.cos(2 * math.pi * j / n), HIP + y, rz * math.sin(2 * math.pi * j / n)) for j in range(n)] for y, rx, rz in prof]
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((q.x, q.y, 0.02)))
    return p.finish(sharp=60)


def neck():
    p = Piece("neck")
    p.lathe([(HIP + 0.33, 0.046), (HIP + 0.36, 0.045), (HIP + 0.40, 0.047)], WHITE, around=16)
    return p.finish()


def sleeve(s):
    p = Piece("sleeve")
    p.egg((s * (OUT - 0.004), SHOULDER, 0), (0.048, 0.045, 0.049), WHITE, around=16, along=10)
    x = [0.0, 0.03, 0.06, 0.085, 0.10, 0.104, 0.098]
    p.tube([(s * (OUT + a), SHOULDER, 0) for a in x], [0.047, 0.0475, 0.048, 0.049, 0.0495, 0.046, 0.034], WHITE, around=16, caps=False)
    return p.finish(sharp=60)


def arm(s):
    p = Piece("arm")
    x = [0.07, 0.10, 0.125, 0.145, 0.165, 0.19, 0.215, 0.235, 0.26, 0.30, 0.34, 0.375]
    p.tube([(s * (OUT + a), SHOULDER, 0) for a in x], [0.033 - 0.006 * i / 11 for i in range(12)], WHITE, around=14, caps=False)
    return p.finish()


def hand(s):
    """A fist, closed round a grip that runs ahead (z): four fingers and a thumb over it."""
    p = Piece("hand")
    c = Vector((s * (OUT + UPPER + FORE + 0.010), SHOULDER, 0))
    p.egg(tuple(c - Vector((s * 0.006, -0.003, 0))), (0.050, 0.044, 0.051), WHITE, around=16, along=10)
    for i, z in enumerate((0.036, 0.0125, -0.0115, -0.034)):
        r = (0.0172, 0.0182, 0.0176, 0.0158)[i]
        q = [c + Vector((s * math.cos(a) * 0.040, math.sin(a) * 0.036, z)) for a in (1.45, 0.95, 0.45, 0.0, -0.45, -0.95, -1.45, -2.0)]
        p.tube([tuple(v) for v in q], [r * 0.80, r, r, r * 1.04, r, r, r * 0.96, r * 0.6], WHITE, around=8)
    q = [c + Vector((s * x, y, z)) for x, y, z in ((-0.032, -0.006, 0.036), (-0.014, -0.030, 0.050), (0.012, -0.043, 0.050), (0.032, -0.040, 0.042))]
    p.tube([tuple(v) for v in b.curve([tuple(v) for v in q], 7)], [0.013, 0.0185, 0.0195, 0.0195, 0.0195, 0.019, 0.017, 0.010], WHITE, around=8)
    return p.finish()


def trim(what, s=1):
    """The knitted edges of a shirt: its neck, its hem, its sleeves."""
    p = Piece("trim")
    ring = lambda y, rx, rz, n=28: [(rx * math.cos(2 * math.pi * j / n), y, rz * math.sin(2 * math.pi * j / n)) for j in range(n)]
    if what == "neck":
        p.tube(ring(HIP + 0.353, 0.055, 0.053), 0.0085, WHITE, around=8, closed=True)
    elif what == "hem":
        rows = [ring(HIP + y, rx, rz) for y, rx, rz in ((-0.060, 0.146, 0.115), (-0.071, 0.153, 0.122), (-0.069, 0.1605, 0.1285), (-0.045, 0.1615, 0.1295), (-0.038, 0.157, 0.125))]
        p.grid(rows, WHITE, around=True, out=lambda q: Vector((q.x, q.y, 0.0001)))
    else:
        x = [0.086, 0.088, 0.103, 0.106, 0.098]
        p.tube([(s * (OUT + a), SHOULDER, 0) for a in x], [0.0475, 0.0515, 0.0525, 0.049, 0.034], WHITE, around=16, caps=False)
    return p.finish(sharp=50)


def seat():
    p = Piece("seat")
    n = 28
    prof = [(-0.018, 0.090, 0.070), (-0.034, 0.132, 0.102), (-0.050, 0.147, 0.115), (-0.062, 0.154, 0.121), (-0.100, 0.152, 0.116), (-0.130, 0.135, 0.100), (-0.152, 0.090, 0.068), (-0.160, 0.010, 0.010)]
    rows = [[(rx * math.cos(2 * math.pi * j / n), HIP + y, rz * math.sin(2 * math.pi * j / n)) for j in range(n)] for y, rx, rz in prof]
    p.grid(rows, WHITE, around=True, out=(0, HIP - 0.03, 0))
    return p.finish(sharp=50)


def leg(s):
    p = Piece("leg")
    n = 18
    prof = [(0.505, 0.060, 0.085), (0.48, 0.075, 0.098), (0.44, 0.077, 0.096), (0.39, 0.074, 0.089), (0.345, 0.070, 0.082), (0.315, 0.068, 0.078), (0.28, 0.066, 0.075), (0.245, 0.065, 0.073), (0.21, 0.064, 0.071), (0.16, 0.064, 0.070),
            (0.105, 0.066, 0.071), (0.095, 0.063, 0.068), (0.098, 0.040, 0.044)]
    rows = [[(s * LEG + rx * math.cos(2 * math.pi * j / n), y, rz * math.sin(2 * math.pi * j / n)) for j in range(n)] for y, rx, rz in prof]
    mid = U((s * LEG, 0, 0))
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((q.x - mid.x, q.y - mid.y, 0.0)))
    return p.finish(sharp=60)


def shoe(s, sole):
    """Round; a white sole (its own piece)."""
    p = Piece("sole" if sole else "shoe")
    n, m = 22, 12
    rows = []
    for i in range(m + 1):
        v = math.pi * i / m
        row = []
        for j in range(n):
            u = 2 * math.pi * j / n
            x, y, z = math.cos(u) * math.sin(v), math.cos(v), math.sin(u) * math.sin(v)
            w = 0.070 * (1 + 0.08 * max(0, z)) * (1 - 0.14 * max(0, -z))
            row.append((s * (LEG + 0.006) + x * w, 0.05 + max(-0.050, y * (0.070 - 0.016 * max(0, z) ** 2)), z * 0.112 + 0.034))
        rows.append(row)
    at = int(m * 0.60)
    rows = rows[at:] if sole else rows[:at + 1]
    p.grid(rows, WHITE, around=True, out=(s * LEG, 0.05, 0.036))
    return p.finish(sharp=55)


def head():
    """The head's skin round, the face's picture on it; ears and a nose apart."""
    p = Piece("face")
    rows, cols = 22, 36
    grid = [[b.head_point(2 * math.pi * j / cols + math.pi, i / rows) for j in range(cols + 1)] for i in range(rows + 1)]

    def uv(i, j):
        a = 360 * j / cols - 180
        return max(0.0, min(1.0, 0.5 + a / 200)), (grid[i][j][1] - b.HEAD_LOW) / (b.HEAD_HIGH - b.HEAD_LOW)
    p.grid([[(x, y + HEAD, z) for x, y, z in r] for r in grid], WHITE, uv=uv, out=(0, HEAD, 0))
    return p.finish()


def ears():
    p = Piece("ears")
    for s in (-1, 1):
        p.egg((s * 0.192, HEAD - 0.012, -0.008), (0.026, 0.046, 0.030), WHITE, Matrix.Rotation(s * 0.25, 3, "Z"), around=12, along=8)
    p.egg((0, HEAD - 0.045, 0.188), (0.021, 0.019, 0.024), WHITE, around=12, along=8)
    return p.finish()


def sword():
    """A painted wooden practice sword: the hand at the origin, the blade along +z; its flat is of its owner's colour (the material "Team"), its edges pale."""
    out = []
    # the blade: a flat middle, two bevelled edges, a rounded point
    st = [(0.070, 0.034), (0.20, 0.035), (0.45, 0.036), (0.70, 0.037), (0.86, 0.036), (0.925, 0.032), (0.965, 0.024), (0.990, 0.013), (1.0, 0.004)]
    flat, edge = Piece("blade"), Piece("edge")
    for sx in (-1, 1):
        flat.grid([[(sx * (0.0125 if w > 0.02 else 0.0125 * w / 0.02), y * w * 0.60, z) for y in (-1, -0.5, 0, 0.5, 1)] for z, w in st], WHITE, out=(-sx, 0, 0.5))
        for sy in (-1, 1):
            t = lambda w: (0.0125 if w > 0.02 else 0.0125 * w / 0.02)
            edge.grid([[(sx * t(w), sy * w * 0.60, z), (sx * t(w) * 0.55, sy * w * 0.92, z), (0, sy * w, z)] for z, w in st], WHITE, out=(0, 0, 0.5))
    out.append((flat.finish(sharp=40), "Team"))
    out.append((edge.finish(sharp=40), "Sword Edge"))
    p = Piece("guard")
    q = b.curve([(0, -0.098, 0.088), (0, -0.060, 0.068), (0, 0, 0.060), (0, 0.060, 0.068), (0, 0.098, 0.088)], 10)
    p.tube(q, [0.010, 0.012, 0.0135, 0.0145, 0.0155, 0.016, 0.0155, 0.0145, 0.0135, 0.012, 0.010], WHITE, around=10)
    for sy in (-1, 1):
        p.egg((0, sy * 0.101, 0.090), (0.0165, 0.0165, 0.0165), WHITE, around=12, along=8)
    p.egg((0, 0, 0.062), (0.022, 0.034, 0.018), WHITE, around=14, along=8)
    p.egg((0, 0, -0.112), (0.027, 0.027, 0.025), WHITE, around=14, along=9)
    p.tube([(0, 0, -0.094), (0, 0, -0.084)], 0.0235, WHITE, around=12)
    out.append((p.finish(sharp=50), "Sword Metal"))
    p = Piece("grip")      # leather, wound
    zs = [-0.088 + 0.145 * i / 24 for i in range(25)]
    p.tube([(0, 0, z) for z in zs], [0.0178 + (0.0026 if i % 3 else -0.0012) for i in range(25)], WHITE, around=12, caps=False)
    out.append((p.finish(), "Sword Grip"))
    return out


# ---- what hangs on what: a corner's place (Unity's axes) -> its bones

def solid(bone):
    return lambda q: {bone: 1.0}


def two(a, c, t):
    """Between two bones; t (0..1) of the second."""
    t = max(0.0, min(1.0, t))
    return {a: 1 - t, c: t} if 0.001 < t < 0.999 else ({c: 1.0} if t >= 0.5 else {a: 1.0})


def parts(who):
    _, _, hair, _, _, _ = who
    yield shirt(), "Shirt", lambda q: two("Hips", "Chest", (q.y - HIP + 0.03) / 0.08)
    yield trim("neck"), "Trim", solid("Chest")
    yield trim("hem"), "Trim", lambda q: two("Hips", "Chest", (q.y - HIP + 0.03) / 0.08)
    yield neck(), "Skin", solid("Chest")
    yield head(), "Face", solid("Head")
    yield ears(), "Skin", solid("Head")
    h = HAIRS[hair]()
    h.data.transform(Matrix.Translation(U((0, HEAD, 0))))
    yield h, "Hair", solid("Head")
    yield seat(), "Trousers", solid("Hips")
    for s, side in ((-1, ".L"), (1, ".R")):
        d = lambda q, s=s: abs(q.x) - OUT
        yield sleeve(s), "Shirt", solid("UpperArm" + side)
        yield trim("sleeve", s), "Trim", solid("UpperArm" + side)
        yield arm(s), "Skin", lambda q, side=side: two("UpperArm" + side, "LowerArm" + side, S(UPPER - 0.045, UPPER + 0.045, abs(q.x) - OUT))
        yield hand(s), "Skin", solid("Hand" + side)
        yield leg(s), "Trousers", lambda q, side=side: two("LowerLeg" + side, "UpperLeg" + side, S(0.235, 0.325, q.y)) if q.y < 0.40 else two("UpperLeg" + side, "Hips", 0.5 * S(0.46, 0.505, q.y))
        yield shoe(s, False), "Shoes", solid("Foot" + side)
        yield shoe(s, True), "Sole", solid("Foot" + side)


BONES = [("Hips", None, (0, HIP, 0), (0, HIP + 0.09, 0)), ("Chest", "Hips", (0, HIP + 0.09, 0), (0, SHOULDER + 0.07, 0)), ("Head", "Chest", (0, SHOULDER + 0.07, 0), (0, HEAD + 0.22, 0))]
for s_, side_ in ((-1, ".L"), (1, ".R")):
    BONES += [("UpperArm" + side_, "Chest", (s_ * OUT, SHOULDER, 0), (s_ * (OUT + UPPER), SHOULDER, 0)), ("LowerArm" + side_, "UpperArm" + side_, (s_ * (OUT + UPPER), SHOULDER, 0), (s_ * (OUT + UPPER + FORE), SHOULDER, 0)),
              ("Hand" + side_, "LowerArm" + side_, (s_ * (OUT + UPPER + FORE), SHOULDER, 0), (s_ * (OUT + UPPER + FORE + 0.08), SHOULDER, 0)),
              ("UpperLeg" + side_, "Hips", (s_ * LEG, 0.48, 0), (s_ * LEG, 0.28, 0.004)), ("LowerLeg" + side_, "UpperLeg" + side_, (s_ * LEG, 0.28, 0.004), (s_ * LEG, 0.08, 0)), ("Foot" + side_, "LowerLeg" + side_, (s_ * LEG, 0.08, 0), (s_ * LEG, 0.03, 0.12))]


def material(name, colour, row=None):
    """Blender's plain one, its base colour what the game takes; a face has its picture over it (only to see it here)."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    lin = (*k.linear(colour), 1.0)
    m.diffuse_color = lin
    nt = m.node_tree
    n = next(q for q in nt.nodes if q.type == "BSDF_PRINCIPLED")
    n.inputs["Base Color"].default_value = lin
    n.inputs["Roughness"].default_value = 0.55
    if row is not None:
        im = nt.nodes.new("ShaderNodeTexImage")
        im.image = bpy.data.images.load(FACES, check_existing=True)
        im.location = (-620, 200)
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.location = (-260, 260)
        mix.inputs[6].default_value = lin
        nt.links.new(im.outputs[1], mix.inputs[0])
        nt.links.new(im.outputs[0], mix.inputs[7])
        nt.links.new(mix.outputs[2], n.inputs["Base Color"])
    return m


def skeleton(name):
    arm_ = bpy.data.armatures.new(name + " bones")
    ob = bpy.data.objects.new(name + " rig", arm_)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, parent, a, c in BONES:
        e = arm_.edit_bones.new(n)
        e.head, e.tail = U(a), U(c)
        if parent:
            e.parent = arm_.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.show_in_front = True
    arm_.display_type = "STICK"
    return ob


def person(who):
    name, skin, hair, hair_c, shirt_c, row = who
    colours = dict(Skin=SKIN[skin], Face=SKIN[skin], Hair=HAIR[hair_c], Shirt=shirt_c, Trousers=TROUSERS, Shoes=SHOE.get(name, shirt_c), Sole=SOLE, Trim=TRIM.get(name, "#FFFFFF"))
    made = []
    for ob, stuff, hangs in parts(who):
        ob.data.materials.clear()
        ob.data.materials.append(material(f"{name} {stuff}", colours[stuff], row if stuff == "Face" else None))
        if stuff == "Face":     # its place on the sheet of faces
            layer = ob.data.uv_layers["UVMap"]
            for q in layer.data:
                q.uv = ((0.004 + q.uv[0] * 0.992) / 4, 1 - (row + 1 - (0.004 + q.uv[1] * 0.992)) / ROWS)
        for v in ob.data.vertices:
            for bone, much in hangs(kit.back(v.co)).items():
                (ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)).add([v.index], much, "REPLACE")
        for extra in [a.name for a in ob.data.color_attributes]:
            ob.data.color_attributes.remove(ob.data.color_attributes[extra])
        if "UV2" in ob.data.uv_layers:
            ob.data.uv_layers.remove(ob.data.uv_layers["UV2"])
        made.append(ob)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in made:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.object.join()
    body = made[0]
    body.name = body.data.name = name
    rig = skeleton(name)
    body.parent = rig
    body.modifiers.new("Skeleton", "ARMATURE").object = rig
    return rig, body


SCRIPT = '''# Press the play button above (or Alt+P): everybody in this file goes into the game.
# Then switch to Unity: it takes them in by itself.
import bpy, os
path = bpy.path.abspath("//../../unity/MoveItGames/Assets/Games/Blade/Art/BladePeople.fbx")
if bpy.context.object and bpy.context.object.mode != "OBJECT":
    bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.export_scene.fbx(filepath=path, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=True, add_leaf_bones=False,
                         bake_anim=False, mesh_smooth_type="OFF", path_mode="STRIP", axis_forward="-Z", axis_up="Y")
print("written:", path)
'''


def make():
    k.clear()
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    scene = bpy.context.scene
    for i, who in enumerate(PEOPLE):
        rig, body = person(who)
        c = bpy.data.collections.new(who[0])
        scene.collection.children.link(c)
        for o in (rig, body):
            scene.collection.objects.unlink(o)
            c.objects.link(o)
        rig.location = U(((i % 5 - 2) * 1.35, 0, -(i // 5) * 1.5))
    made = sword()
    for ob, m in made:
        ob.data.materials.clear()
        ob.data.materials.append(material(m, {"Team": "#2F6FE4", "Sword Edge": "#FBF1DC", "Sword Metal": "#E8B44C", "Sword Grip": "#6B4128"}[m]))
        for extra in [a.name for a in ob.data.color_attributes]:
            ob.data.color_attributes.remove(ob.data.color_attributes[extra])
    bpy.ops.object.select_all(action="DESELECT")
    for ob, _ in made:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = made[0][0]
    bpy.ops.object.join()
    blade = made[0][0]
    blade.name = blade.data.name = "Sword"
    blade.location = U((-3.9, 0.9, 0))
    c = bpy.data.collections.new("Sword")
    scene.collection.children.link(c)
    scene.collection.objects.unlink(blade)
    c.objects.link(blade)
    # something to see them by when the file is opened
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(48), 0, math.radians(-28))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cam.location, cam.rotation_euler = (0, -8.5, 2.4), (math.radians(80), 0, 0)
    scene.collection.objects.link(cam)
    scene.camera = cam
    text = bpy.data.texts.new("Export to Tundu")
    text.write(SCRIPT)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                area.spaces[0].shading.type = "MATERIAL"
    bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, relative_remap=True)
    print("made", BLEND, {o.name: len(o.data.loop_triangles) or sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH"})


def shown(names=None):
    """Everybody drawn as the game does: the same light ball, their own colours."""
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        for slot in o.material_slots:
            m = slot.material
            if m is None or m.name.startswith("shown "):
                continue
            n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None)
            c = n.inputs["Base Color"].default_value if n else m.diffuse_color
            hexa = "#" + "".join(f"{int(max(0, min(1, kit.srgb(v))) * 255 + 0.5):02X}" for v in c[:3])
            kind = "skin" if "Skin" in m.name or "Face" in m.name else "hair" if "Hair" in m.name else "leather" if any(q in m.name for q in ("Shoes", "Metal", "Team")) else "cloth"
            slot.material = k.shine("shown " + m.name, kind, hexa, decal=FACES if "Face" in m.name else None, tile=(1, 1, 0, 0))
        if "Col" not in o.data.color_attributes:
            col = o.data.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
            for q in col.data:
                q.color = (1, 1, 1, 1)


def main(flags):
    if not os.path.exists(BLEND) or "--again" in flags:
        make()
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    if "--export" in flags:
        exec(bpy.data.texts["Export to Tundu"].as_string() if "Export to Tundu" in bpy.data.texts else SCRIPT, {})
    if "--preview" in flags:
        shown()
        out = kit.k.PREVIEWS
        k.render(os.path.join(out, "people.png"), (0, 1.9, 9.5), (0, 0.72, -0.6), 17, (1500, 640), "#A9D8F0")
        # (their faces for the screen: the head alone, clear round it)
        for o in bpy.data.objects:
            o.hide_render = True
        for name, *_ in PEOPLE:
            o = bpy.data.objects.get(name)
            if o is None:
                continue
            o.hide_render = False
            at = kit.back(o.matrix_world.translation)
            eye = (at.x, HEAD + 0.02, at.z + 6)
            k.render(os.path.join(HERE, "portraits", name.lower() + ".png"), eye, (at.x, HEAD + 0.02, at.z), 5.6, (384, 384), clear=True)
            o.hide_render = True
