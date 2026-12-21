"""Boks!'s boxers as code (2026-12-17), after the way Wii Sports' are built: a big smooth head with a painted face, a plain cone
of a body, flared shorts, thin legs in big shoes, no arms, and gloves nearly as big as the head. Each part is its own
piece with its origin at its joint (the game stands them together: RingBoxer.cs); the heads, hair and colours are ours.

Metres, the boxer 1.46 m tall: the sole 0, the hips 0.58, the head's middle 1.18."""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

import common as k
from common import Piece, WHITE, mat, own

HEAD_W, HEAD_D, HEAD_LOW, HEAD_HIGH = 0.195, 0.185, -0.235, 0.225  # in step with tools/ring/faces.py
HIPS, HEAD_AT, TORSO, THIGH, SHIN, ANKLE = 0.58, 1.18, 0.36, 0.20, 0.20, 0.075


def head_point(phi, v, grow=0.0):
    """On the head: phi round it from the nose (+ to its right), v from the crown (0) to under the chin (1)."""
    s, c = math.sin(math.pi * v) ** 0.84 if 0 < v < 1 else 0.0, math.cos(math.pi * v)
    low = max(0.0, -c)
    y = c * (HEAD_HIGH if c > 0 else -HEAD_LOW)
    x = HEAD_W * s * (1 - 0.18 * low ** 1.7) * math.sin(phi)
    z = HEAD_D * s * (1 - 0.06 * low) * math.cos(phi) + 0.014 * low
    if grow:
        n = Vector((x / HEAD_W ** 2, y / 0.23 ** 2, z / HEAD_D ** 2)).normalized()
        x, y, z = x + n.x * grow, y + n.y * grow, z + n.z * grow
    return x, y, z


def v_at(y):
    """Where the head is this high over its middle."""
    return math.acos(max(-1, min(1, y / (HEAD_HIGH if y > 0 else -HEAD_LOW)))) / math.pi


def head():
    p = Piece("Head")
    rows, cols = 22, 36
    grid = [[head_point(2 * math.pi * j / cols + math.pi, i / rows) for j in range(cols + 1)] for i in range(rows + 1)]

    def uv(i, j):
        a = 360 * j / cols + 180 - 360  # -180 .. 180 from the nose
        y = grid[i][j][1]
        return max(0.0, min(1.0, 0.5 + a / 200)), (y - HEAD_LOW) / (HEAD_HIGH - HEAD_LOW)
    p.grid(grid, lambda i, j: mat(1 - 0.22 * k_smooth(0.86, 1.0, i / rows)), uv=uv, out=(0, 0, 0))
    clear = lambda a, b: (0.0, 0.0)
    # ears and a small nose
    for s in (-1, 1):
        fs = p.egg((s * 0.192, -0.012, -0.008), (0.026, 0.046, 0.030), WHITE, Matrix.Rotation(s * 0.25, 3, "Z"), around=10, along=7)
        blank(p, fs)
        fs = p.egg((s * 0.207, -0.012, 0.004), (0.013, 0.028, 0.017), mat(0.80), around=8, along=5)
        blank(p, fs)
    fs = p.egg((0, -0.045, 0.188), (0.022, 0.020, 0.026), WHITE, around=12, along=8)
    blank(p, fs)
    return p.finish()


def blank(p, faces):
    for f in faces:
        for loop in f.loops:
            loop[p.uv].uv = (0.0, 0.0)


def k_smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---- hair: a shell over the head, down to an edge all its own

def shell(p, edge, thick, hang=None, flare=None, cols=48, rows=9, down=5, colour=WHITE, span=(-math.pi, math.pi), start=0.0):
    """edge(phi) -> how high over the head's middle the hair ends; thick(phi, t) its depth (t: 0 the crown .. 1 the edge);
    hang(phi) how far it falls on below that, flare(phi) how far out it swings."""
    whole = span[1] - span[0] > 6.28
    n = cols if whole else cols + 1
    lines = []
    for j in range(n):
        phi = span[0] + (span[1] - span[0]) * j / cols
        ve = v_at(edge(phi))
        v0 = start(phi) if callable(start) else start
        pts = [head_point(phi, v0 + (ve - v0) * i / rows, thick(phi, i / rows)) for i in range(rows + 1)]
        h = hang(phi) if hang else 0.0
        out = Vector((math.sin(phi), 0, math.cos(phi)))
        last = Vector(pts[-1])
        if hang:
            for i in range(1, down + 1):
                t = i / down
                f = (flare(phi) if flare else 0.0) * t * t
                pts.append(tuple(last + Vector((0, -h * t, 0)) + out * f))
        last = Vector(pts[-1])
        th = max(0.016, thick(phi, 1.0))
        pts.append(tuple(last - out * th * 0.75 + Vector((0, -0.004 if h < 0.01 else 0.0, 0))))
        pts.append(tuple(last - out * (th + 0.030) + Vector((0, 0.030, 0))))
        lines.append(pts)
    grid = [[lines[j][i] for j in range(n)] for i in range(len(lines[0]))]
    last = len(grid) - 1

    def c(i, j):
        if i >= last - 1 and colour is WHITE:
            return mat(0.45)
        return colour
    if start and not whole or callable(start):  # its upper edge tucked in too
        top = [tuple(Vector(grid[0][j]) * 0.93) for j in range(n)]
        grid.insert(0, top)
    return p.grid(grid, c, around=whole, out=(0, 0, 0))


def wave(x, n):
    """A saw of points, 0 .. 1."""
    t = (x * n) % 1.0
    return 1 - abs(2 * t - 1)


def front(phi, width):
    """1 at the face's middle, 0 beyond `width` radians to its side."""
    return k_smooth(width, width * 0.55, abs(phi))


def hair_short():
    """The person's: short, a little up in front, trimmed at the neck (it's seen from behind)."""
    p = Piece("Hair_Short")

    def edge(a):
        f = front(a, 1.25)
        side = k_smooth(1.0, 1.35, abs(a)) * k_smooth(2.15, 1.75, abs(a))
        return 0.125 * f + (1 - f) * (-0.075 + 0.085 * side) - 0.030 * k_smooth(2.3, 3.0, abs(a))

    def thick(a, t):
        return 0.030 + 0.030 * front(a, 1.3) * k_smooth(0.30, 0.85, t) - 0.012 * k_smooth(0.75, 1.0, t) * (1 - front(a, 1.2))
    shell(p, edge, thick, cols=48, rows=10)
    return p.finish(sharp=70)


def hair_long():
    """Straight, to the shoulders, a fringe."""
    p = Piece("Hair_Long")

    def edge(a):
        f = front(a, 1.02)
        return f * (0.085 + 0.030 * wave(a / 2.0 + 0.5, 5)) + (1 - f) * -0.02

    def thick(a, t):
        return 0.028 + 0.016 * k_smooth(0.1, 0.8, t) * (1 - 0.4 * front(a, 0.9))

    def hang(a):
        return (1 - front(a, 1.10)) * (0.225 + 0.012 * wave(a / 6.2832, 14))
    shell(p, edge, thick, hang, lambda a: 0.030 * (1 - front(a, 1.1)), cols=56, rows=9, down=5)
    return p.finish(sharp=70)


def hair_side():
    """Parted on one side, swept over."""
    p = Piece("Hair_Side")

    def edge(a):
        f = front(a, 1.18)
        part = k_smooth(-0.75, 0.75, a)
        return f * (0.150 - 0.055 * part) + (1 - f) * (-0.030 - 0.045 * k_smooth(2.0, 2.8, abs(a)))

    def thick(a, t):
        over = k_smooth(-0.62, -0.40, a) * front(a - 0.35, 1.5)
        return 0.024 + 0.034 * over * k_smooth(0.1, 0.7, t)
    shell(p, edge, thick, cols=48, rows=10)
    return p.finish(sharp=60)


def hair_tail():
    """Drawn back smooth into a high tail."""
    p = Piece("Hair_Tail")

    def edge(a):
        f = front(a, 1.22)
        return f * 0.138 + (1 - f) * (-0.015 - 0.05 * k_smooth(2.0, 2.9, abs(a)))
    shell(p, edge, lambda a, t: 0.020 + 0.006 * math.sin(a * 9) * 0.35 * k_smooth(0.2, 0.7, t), cols=48, rows=9)
    path = [(0, 0.150, -0.165), (0, 0.205, -0.235), (0, 0.170, -0.315), (0, 0.060, -0.345), (0, -0.075, -0.325), (0, -0.185, -0.270)]
    fine = curve(path, 18)
    n = len(fine)
    p.tube(fine, [0.030 + 0.046 * math.sin(math.pi * min(1, (i / (n - 1)) * 1.05) ** 0.8) if i < n - 1 else 0.006 for i in range(n)], WHITE, around=14)
    p.tube(ring((0, 0.172, -0.192), 0.034, Vector((0, 0.62, -0.78)), 14), 0.013, own("#E8443A"), around=8, closed=True)
    return p.finish(sharp=60)


def hair_curly():
    """A big round head of curls."""
    p = Piece("Hair_Curly")
    rnd = random.Random(3)

    def edge(a):
        f = front(a, 1.10)
        return f * 0.105 + (1 - f) * (-0.055 - 0.03 * k_smooth(2.0, 2.9, abs(a)))

    def thick(a, t):
        return 0.070 + 0.018 * (1 - t)
    shell(p, edge, thick, cols=40, rows=8)
    # curls: balls sunk into it
    spots = []
    for i in range(1500):
        a, v = rnd.uniform(-math.pi, math.pi), math.acos(1 - 2 * rnd.random()) / math.pi
        y = head_point(a, v)[1]
        if y < edge(a) + 0.012:
            continue
        q = Vector(head_point(a, v, 0.060 + 0.016 * (1 - v)))
        if all((q - s).length > 0.060 for s in spots):
            spots.append(q)
            p.egg(tuple(q), (0.045, 0.045, 0.045), WHITE, around=9, along=6)
    return p.finish(sharp=70)


def hair_spikes():
    """Short at the sides, spikes on top."""
    p = Piece("Hair_Spikes")

    def edge(a):
        f = front(a, 1.2)
        return f * 0.135 + (1 - f) * (-0.030 - 0.04 * k_smooth(2.0, 2.9, abs(a)))
    shell(p, edge, lambda a, t: 0.018 + 0.010 * (1 - t), cols=44, rows=8)
    for row, (v, count, length, lean) in enumerate([(0.335, 7, 0.115, 0.34), (0.22, 6, 0.135, 0.12), (0.11, 5, 0.135, -0.16), (0.20, 5, 0.120, -0.50), (0.31, 5, 0.105, -0.72)]):
        back = row >= 3
        for i in range(count):
            u = (i + 0.5) / count * 2 - 1
            a = u * 1.12 if not back else math.pi + u * 0.95
            if row == 2:
                a = u * math.pi
                v_ = 0.10
            else:
                v_ = v
            base = Vector(head_point(a, v_, 0.004))
            n = Vector((base.x / HEAD_W ** 2, base.y / 0.23 ** 2, base.z / HEAD_D ** 2)).normalized()
            way = (n + Vector((0, 0.55, lean))).normalized()
            spike(p, base, way, 0.052, length * (1 - 0.18 * abs(u)))
    return p.finish(sharp=70)


def spike(p, base, way, r, length):
    side = way.orthogonal().normalized()
    up = way.cross(side)
    rows = []
    for i in range(6):
        t = i / 5
        c = base + way * length * t - way * 0.02 + Vector((0, -0.02 * t * t, 0))
        q = r * (1 - t) ** 0.85 + 0.002
        rows.append([tuple(c + (side * math.cos(2 * math.pi * j / 9) + up * math.sin(2 * math.pi * j / 9)) * q) for j in range(9)])
    mid = base + way * length * 0.4
    p.grid(rows, WHITE, around=True, out=tuple(mid), cap1=True)


def hair_slick():
    """Combed back, and a full beard."""
    p = Piece("Hair_Slick")

    def edge(a):
        f = front(a, 1.12)
        peak = 0.020 * k_smooth(0.30, 0.0, abs(a))
        return f * (0.152 - peak) + (1 - f) * (0.040 - 0.075 * k_smooth(1.7, 2.3, abs(a)) - 0.06 * k_smooth(2.3, 2.9, abs(a)))
    shell(p, edge, lambda a, t: 0.026 + 0.012 * front(a, 1.2) * (1 - t) + 0.0035 * math.sin(a * 16) * k_smooth(0.15, 0.5, t), cols=64, rows=10)

    def top(a):
        s = abs(a)
        y = -0.170 + 0.085 * k_smooth(0.22, 0.70, s) + 0.035 * k_smooth(0.8, 1.2, s)
        return v_at(y)
    shell(p, lambda a: -0.2345, lambda a, t: 0.004 + (0.026 * math.sin(math.pi * min(1, 0.22 + 0.78 * t))) * k_smooth(1.28, 1.0, abs(a)), cols=34, rows=8, span=(-1.28, 1.28), start=top)
    return p.finish(sharp=60)


def hair_king():
    """Bald but for the sides, and a small gold crown."""
    p = Piece("Hair_King")

    def edge(a):
        return -0.075 - 0.03 * k_smooth(2.0, 2.9, abs(a))

    def top(a):
        return v_at(0.055 + 0.02 * k_smooth(1.4, 2.4, abs(a)))
    lo, hi = 1.30, 2 * math.pi - 1.30
    shell_band(p, edge, top, lo, hi, 0.024, 36)
    gold = own("#F6B92B")
    deep = own("#C9821A")
    # the crown: a band and eight points, a ball on each
    n = 48
    rows = []
    for t, r, y in ((0, 0.150, 0.150), (0.2, 0.158, 0.150), (0.4, 0.158, 0.172), (0.55, 0.152, 0.176)):
        rows.append([(r * math.sin(2 * math.pi * j / n), y, r * 0.95 * math.cos(2 * math.pi * j / n) - 0.005) for j in range(n)])
    tip = [(0.168 * math.sin(2 * math.pi * j / n), 0.196 + 0.062 * wave(j / n, 8), 0.168 * 0.95 * math.cos(2 * math.pi * j / n) - 0.005) for j in range(n)]
    rows.append(tip)
    inner = [(q[0] * 0.95, q[1] - 0.004, (q[2] + 0.005) * 0.95 - 0.005) for q in tip]
    rows.append(inner)
    rows.append([(0.140 * math.sin(2 * math.pi * j / n), 0.160, 0.140 * 0.95 * math.cos(2 * math.pi * j / n) - 0.005) for j in range(n)])
    p.grid(rows[:5], lambda i, j: gold if i > 1 else deep, around=True, out=(0, 0.19, -0.005))
    p.grid(rows[4:], lambda i, j: deep, around=True, out=lambda mid: -(mid - k.U((0, mid.z, -0.005))))
    for j in range(8):
        a = 2 * math.pi * (j + 0.5) / 8
        p.egg((0.168 * math.sin(a), 0.264, 0.168 * 0.95 * math.cos(a) - 0.005), (0.014, 0.014, 0.014), own("#FFE08A"), around=8, along=6)
    return p.finish(sharp=40)


def shell_band(p, edge, top, lo, hi, thick, cols):
    rows = []
    for j in range(cols + 1):
        a = lo + (hi - lo) * j / cols
        ph = a if a <= math.pi else a - 2 * math.pi
        v0, v1 = top(ph), v_at(edge(ph))
        end = min(1.0, min(j, cols - j) / 3)
        pts = [head_point(ph, v0, -0.01)]
        for i in range(7):
            t = i / 6
            pts.append(head_point(ph, v0 + (v1 - v0) * t, (0.004 + thick * math.sin(math.pi * (0.12 + 0.76 * t)) * end)))
        pts.append(head_point(ph, v1, -0.01))
        rows.append(pts)
    p.grid([[rows[j][i] for j in range(cols + 1)] for i in range(len(rows[0]))], WHITE, out=(0, 0, 0))


def curve(pts, n):
    """A smooth line through points."""
    P = [Vector(q) for q in pts]
    out = []
    m = len(P) - 1
    for i in range(n + 1):
        u = i / n * m
        a = min(int(u), m - 1)
        t = u - a
        p0, p1, p2, p3 = P[max(a - 1, 0)], P[a], P[a + 1], P[min(a + 2, m)]
        out.append(tuple(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)))
    return out


def ring(at, r, axis, n):
    a = axis.normalized()
    s = a.orthogonal().normalized()
    u = a.cross(s)
    return [tuple(Vector(at) + (s * math.cos(2 * math.pi * j / n) + u * math.sin(2 * math.pi * j / n)) * r) for j in range(n)]


# ---- the body

def torso():
    """From the hips (its origin) to the neck: a plain cone, round at the top."""
    p = Piece("Torso")
    prof = [(-0.05, 0.148, 0.118), (0.0, 0.148, 0.118), (0.06, 0.143, 0.115), (0.13, 0.133, 0.108), (0.20, 0.121, 0.100), (0.265, 0.108, 0.092), (0.305, 0.097, 0.085),
            (0.332, 0.082, 0.074), (0.350, 0.064, 0.060), (0.362, 0.050, 0.048), (0.395, 0.046, 0.045)]
    n = 28
    rows = [[(rx * math.cos(2 * math.pi * j / n), y, rz * math.sin(2 * math.pi * j / n)) for j in range(n)] for y, rx, rz in prof]
    last = len(prof) - 1
    p.grid(rows, lambda i, j: mat(0.62) if i >= last else mat(0.80) if i == last - 1 else WHITE, around=True, out=lambda mid: Vector((mid.x, mid.y, 0.02)))
    return p.finish()


def hips():
    """The top of the shorts: a white band, down to where the legs part."""
    p = Piece("Hips")
    n = 28
    prof = [(0.016, 0.146, 0.116, 1), (0.018, 0.157, 0.127, 1), (-0.020, 0.159, 0.129, 1), (-0.0201, 0.156, 0.126, 0), (-0.060, 0.162, 0.127, 0), (-0.100, 0.166, 0.124, 0),
            (-0.135, 0.160, 0.112, 0), (-0.160, 0.120, 0.080, 0), (-0.172, 0.010, 0.010, 0)]
    rows = [[(rx * math.cos(2 * math.pi * j / n), y, rz * math.sin(2 * math.pi * j / n)) for j in range(n)] for y, rx, rz, _ in prof]
    white = own("#F4F4F2")
    p.grid(rows[:3], white, around=True, out=lambda mid: Vector((mid.x, mid.y, 0)))
    p.grid(rows[3:], WHITE, around=True, out=k_mid((0, -0.03, 0)))
    # the stripe down each side
    return p.finish(sharp=50)


def k_mid(at):
    c = k.U(at)
    return lambda mid: mid - c


def thigh(side):
    """One leg of the shorts, from the hip joint down, wide at its hem, a white stripe outside."""
    p = Piece("Thigh_R" if side > 0 else "Thigh_L")
    n = 24
    prof = [(0.060, 0.050, 0.070), (0.045, 0.072, 0.104), (0.015, 0.084, 0.120), (-0.03, 0.088, 0.121), (-0.08, 0.091, 0.117), (-0.14, 0.097, 0.114), (-THIGH + 0.008, 0.103, 0.113),
            (-THIGH, 0.1035, 0.1135)]
    rows = [[(r * math.cos(2 * math.pi * (j + 0.5) / n), y, rz * math.sin(2 * math.pi * (j + 0.5) / n)) for j in range(n)] for y, r, rz in prof]
    white = own("#F4F4F2")
    middle = 0 if side > 0 else n // 2
    strip = {(middle - 1) % n, (middle - 2) % n, middle % n, (middle - 0) % n}
    faces = p.grid(rows, WHITE, around=True, out=lambda mid: Vector((mid.x, mid.y, 0.0)))
    for f in faces:
        c = f.calc_center_median()
        a = math.degrees(math.atan2(-c.y, -c.x * side))  # 0 = straight out to its side
        if abs(a) < 24:
            for loop in f.loops:
                p.paint(loop, white)
    inner = [(-THIGH, 0.1035), (-THIGH + 0.004, 0.094), (-THIGH + 0.10, 0.050)]
    p.lathe(inner, lambda i, j: mat((0.75, 0.45, 0.25)[i]), around=n, inside=True, squash=1.09)
    return p.finish(sharp=50)


def shin():
    """A thin leg from the knee down, a white sock."""
    p = Piece("Shin")
    sock = own("#F2F2F0")
    p.lathe([(0.03, 0.030), (0.0, 0.040), (-0.05, 0.041), (-0.10, 0.039), (-0.15, 0.037), (-SHIN, 0.038), (-SHIN - 0.02, 0.030)], sock, around=14)
    return p.finish()


def shoe():
    """Big and round, flat underneath; the origin at the ankle, the toe ahead."""
    p = Piece("Shoe")
    n, m = 22, 12
    rows = []
    for i in range(m + 1):
        v = math.pi * i / m
        row = []
        for j in range(n):
            u = 2 * math.pi * j / n
            x, y, z = math.cos(u) * math.sin(v), math.cos(v), math.sin(u) * math.sin(v)
            w = 0.074 * (1 + 0.10 * max(0, z)) * (1 - 0.16 * max(0, -z))
            y_ = y * (0.078 if z < 0 else 0.078 - 0.020 * z * z)
            row.append((x * w, max(-0.050, y_), z * 0.122 + 0.042))
        rows.append(row)
    p.grid(rows, lambda i, j: own("#FAFAF8") if i < m * 0.72 else own("#D9DADC"), around=True, out=(0, 0, 0.042))
    return p.finish(sharp=55)


# ---- the glove: lumps of clay run together, then its cuff and laces

def glove(side):
    """The fist along +z, the back of the hand up, the thumb on its inner side; the origin in the middle of the fist."""
    name = "Glove_R" if side > 0 else "Glove_L"
    inner = -side
    lumps = [  # at, radii, turn (degrees about x, y, z)
        ((0, 0.010, 0.010), (0.122, 0.100, 0.150), (3, 0, 0)),           # the back of the hand
        ((0, 0.000, 0.066), (0.124, 0.102, 0.100), (12, 0, 0)),          # the knuckles
        ((0, -0.054, 0.070), (0.108, 0.064, 0.080), (28, 0, 0)),         # the fingers, rolled under
        ((0, -0.016, -0.060), (0.098, 0.080, 0.096), (0, 0, 0)),         # the palm
        ((0, 0.0, -0.112), (0.079, 0.074, 0.062), (0, 0, 0)),            # the wrist
    ]
    thumb = [((inner * 0.112, -0.006, -0.028), (0.044, 0.048, 0.082), (0, -inner * 16, 0)), ((inner * 0.116, -0.022, 0.050), (0.042, 0.043, 0.058), (10, inner * 14, 0))]

    def clay(parts, voxel, smooth):
        q = Piece("clay")
        for at, r, (ax, ay, az) in parts:
            turn = Matrix.Rotation(math.radians(az), 3, "Z") @ Matrix.Rotation(math.radians(ay), 3, "Y") @ Matrix.Rotation(math.radians(ax), 3, "X")
            q.egg(at, r, WHITE, turn, around=32, along=20)
        ob = q.finish()
        r = ob.modifiers.new("r", "REMESH")
        r.mode, r.voxel_size = "VOXEL", voxel
        s = ob.modifiers.new("s", "CORRECTIVE_SMOOTH" if False else "SMOOTH")
        s.factor, s.iterations = 0.5, smooth
        return bake(ob)
    hand, finger = clay(lumps, 0.006, 14), clay(thumb, 0.005, 10)
    # the two nearly one, a groove left between them
    q = Piece("both")
    for me in (hand, finger):
        q.bm.from_mesh(me)
    ob = q.finish()
    r = ob.modifiers.new("r", "REMESH")
    r.mode, r.voxel_size = "VOXEL", 0.0055
    s = ob.modifiers.new("s", "SMOOTH")
    s.factor, s.iterations = 0.5, 5
    fine = bake(ob, keep=True)
    low = fine.copy(); low.data = fine.data.copy()
    bpy.context.scene.collection.objects.link(low)
    d = low.modifiers.new("d", "DECIMATE")
    d.ratio = 2300 / max(1, sum(len(q.vertices) - 2 for q in low.data.polygons))
    body = bake(low, keep=True)
    body.data.shade_smooth()
    # the fine one's normals on the light one
    t = body.modifiers.new("n", "DATA_TRANSFER")
    t.object, t.use_loop_data, t.data_types_loops, t.loop_mapping = fine, True, {"CUSTOM_NORMAL"}, "POLYINTERP_NEAREST"
    body = bake(body, keep=True)
    me = body.data
    if "Col" not in me.color_attributes:
        me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    col = me.color_attributes["Col"]
    for i in range(len(me.loops)):
        col.data[i].color = (1, 1, 1, 1)
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap"); me.uv_layers.new(name="UV2")
    trim = trims(side)
    bpy.ops.object.select_all(action="DESELECT")
    trim.select_set(True); body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    body.name = name; body.data.name = name
    bpy.data.objects.remove(fine, do_unlink=True)
    return body


def trims(side):
    """Cuff, band, opening, laces and the seam."""
    p = Piece("trim")
    white, off, hole = own("#F5F3EE"), own("#DDD8CF"), own("#3A2418")
    z = -0.150
    p.lathe([(z + 0.018, 0.072), (z + 0.006, 0.083), (z - 0.010, 0.086), (z - 0.030, 0.084)], white, around=26, axis="z")
    p.lathe([(z - 0.030, 0.084), (z - 0.034, 0.081), (z - 0.084, 0.086)], WHITE, around=26, axis="z")
    p.lathe([(z - 0.084, 0.086), (z - 0.088, 0.092), (z - 0.104, 0.094), (z - 0.112, 0.090)], white, around=26, axis="z")
    p.lathe([(z - 0.112, 0.090), (z - 0.108, 0.078), (z - 0.070, 0.064), (z - 0.026, 0.0005)], lambda i, j: off if i == 0 else hole, around=26, axis="z", inside=True)
    # laces under the wrist, where the palm is
    for i in range(4):
        zz = -0.070 - 0.034 * i
        y = -0.101 + 0.0045 * i
        for s in (-1, 1):
            a, b = (s * 0.030, y + 0.006, zz + 0.012), (-s * 0.030, y + 0.006, zz - 0.020)
            mid = (0, y - 0.008 - (0.004 if s > 0 else 0), zz - 0.004)
            p.tube(curve([a, mid, b], 5), 0.0062, white, around=6)
    for s in (-1, 1):  # the bow
        p.tube(curve([(0, -0.094, -0.196), (s * 0.034, -0.104, -0.182), (s * 0.052, -0.104, -0.206), (s * 0.026, -0.100, -0.216), (0, -0.094, -0.198)], 12), 0.006, white, around=6)
    return p.finish(sharp=50)


def bake(ob, keep=False):
    """The modifiers worked out: a mesh (or the object with it)."""
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    if keep:
        ob.modifiers.clear()
        ob.data = me
        return ob
    bpy.data.objects.remove(ob, do_unlink=True)
    return me


PIECES = [head, torso, hips, lambda: thigh(-1), lambda: thigh(1), shin, shoe, lambda: glove(-1), lambda: glove(1),
          hair_short, hair_long, hair_side, hair_tail, hair_curly, hair_spikes, hair_slick, hair_king]

# for the previews (the game's are in RingLooks.cs: keep them in step): skin, hair piece, its colour, shorts, gloves
LOOKS = [
    ("you", "#E2A27C", "Hair_Short", "#3A2A26", "#1FA35A", "#1F3FD0"),
    ("Arta", "#F2BE9C", "Hair_Long", "#B9783A", "#F08BB0", "#D81F26"),
    ("Dritan", "#E8AE88", "Hair_Side", "#6B4227", "#3D7FD0", "#D81F26"),
    ("Mira", "#C98A62", "Hair_Tail", "#2B2024", "#8A4FC0", "#D81F26"),
    ("Genti", "#8A5638", "Hair_Curly", "#231A1A", "#F2B62C", "#D81F26"),
    ("Lori", "#F0BC98", "Hair_Spikes", "#C8552A", "#22A59A", "#D81F26"),
    ("Kampioni", "#D39A72", "Hair_Slick", "#2A2022", "#2B2B33", "#D81F26"),
    ("Mbreti", "#E6AC88", "Hair_King", "#A9A9B0", "#6C2BB0", "#D81F26"),
]


def build():
    k.clear()
    obs = [f() for f in PIECES]
    return {o.name: o for o in obs}


def stand(pieces, look, at=(0, 0, 0), turn=0.0, face=0, alpha=1.0, guard=((-0.24, 1.02, 0.30), (0.24, 1.02, 0.30)), lean=0.0):
    """A boxer put together for a preview, facing +z turned by `turn` degrees."""
    n, skin, hair, hc, shorts, gl = look
    row = [q[0] for q in LOOKS].index(n)
    faces = os.path.join(k.ART, "ring_faces.png")
    made = []

    def put(piece, stuff, colour, p, rot=(0, 0, 0), scale=(1, 1, 1), **kw):
        src = pieces[piece]
        ob = src.copy(); ob.data = src.data.copy()
        ob.hide_render = False
        bpy.context.scene.collection.objects.link(ob)
        m = k.shine(f"{n}-{piece}-{face}-{alpha}", stuff, colour, alpha=alpha if "Glove" not in piece else 1.0, **kw)
        ob.data.materials.clear(); ob.data.materials.append(m)
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        w = (at[0] + p[0] * c + p[2] * s, at[1] + p[1], at[2] - p[0] * s + p[2] * c)
        ob.location = k.U(w)
        # Unity's turns (about y to the right, x down) in Blender's axes
        ob.rotation_mode = "XYZ"
        ry = Matrix.Rotation(-math.radians(turn + rot[1]), 3, "Z")
        rx = Matrix.Rotation(math.radians(rot[0]), 3, "X")
        rz = Matrix.Rotation(math.radians(rot[2]), 3, "Y")
        ob.rotation_euler = (ry @ rx @ rz).to_euler()
        ob.scale = scale
        made.append(ob)
    put("Torso", "skin", skin, (0, HIPS, 0))
    put("Head", "skin", skin, (0, HEAD_AT, 0.0), decal=faces, tile=(4, len(LOOKS), face, row))
    put(hair, "hair", hc, (0, HEAD_AT, 0.0))
    put("Hips", "cloth", shorts, (0, HIPS, 0))
    for s, t in ((-1, "Thigh_L"), (1, "Thigh_R")):
        put(t, "cloth", shorts, (s * 0.076, HIPS - 0.10, 0), rot=(0, 0, s * 5))
        put("Shin", "cloth", "#FFFFFF", (s * 0.098, HIPS - 0.29, 0.0), rot=(0, 0, s * 3))
        put("Shoe", "cloth", "#FFFFFF", (s * 0.110, 0.05, 0.0), rot=(0, s * 12, 0))
    if guard:
        for s, t, g in ((-1, "Glove_L", guard[0]), (1, "Glove_R", guard[1])):
            put(t, "leather", gl, g, rot=(-62, -s * 8, 0))
    return made


def preview():
    pieces = build()
    for o in pieces.values():
        o.hide_render = True
    made = []
    for i, look in enumerate(LOOKS):
        made += stand(pieces, look, ((i - 3.5) * 0.92, 0, 0), turn=180 + 12)
    k.render(os.path.join(k.PREVIEWS, "lineup.png"), (0, 1.0, -8.5), (0, 0.74, 0), 13.5, (1920, 520), "#2A2E3C")
    for o in made:
        bpy.data.objects.remove(o, do_unlink=True)
    made = []
    for i, look in enumerate(LOOKS):
        made += stand(pieces, look, ((i - 3.5) * 0.92, 0, 0), turn=-25, face=(0, 3, 2, 1)[i % 4], guard=None)
    k.render(os.path.join(k.PREVIEWS, "lineup_back.png"), (0, 1.0, -8.5), (0, 0.74, 0), 13.5, (1920, 520), "#2A2E3C")
    for o in made:
        bpy.data.objects.remove(o, do_unlink=True)
    # the gloves from all round
    made = []
    for i, (rx, ry) in enumerate([(0, 180), (0, 0), (0, 90), (0, -90), (-90, 0), (-62, 0), (-62, 180), (90, 0)]):
        src = pieces["Glove_R"]
        ob = src.copy(); bpy.context.scene.collection.objects.link(ob); ob.hide_render = False
        ob.data = src.data.copy()
        ob.data.materials.clear(); ob.data.materials.append(k.shine("glove" + ("b" if i % 2 else "r"), "leather", "#1F3FD0" if i % 2 else "#D81F26"))
        ob.location = k.U(((i - 3.5) * 0.42, 0, 0))
        ob.rotation_euler = (Matrix.Rotation(-math.radians(ry), 3, "Z") @ Matrix.Rotation(math.radians(rx), 3, "X")).to_euler()
        made.append(ob)
    k.render(os.path.join(k.PREVIEWS, "gloves.png"), (0, 0.5, -5), (0, 0, 0), 5.8, (1920, 300), "#9CC3D0")


PORTRAITS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "portraits")


def portraits():
    """Every boxer's head from the front, clear round it, for the HUD (tools/ring/hud.py)."""
    pieces = build()
    for o in pieces.values():
        o.hide_render = True
    for look in LOOKS:
        made = stand(pieces, look, turn=180, guard=None)
        for o in made:
            if o.data.name.startswith(("Torso", "Hips", "Thigh", "Shin", "Shoe")):
                o.hide_render = True
        k.render(os.path.join(PORTRAITS, look[0].lower() + ".png"), (0, HEAD_AT + 0.02, -6), (0, HEAD_AT + 0.02, 0), 6.0, (384, 384), clear=True)
        for o in made:
            bpy.data.objects.remove(o, do_unlink=True)
    src = pieces["Glove_R"]
    ob = src.copy()
    ob.data = src.data.copy()
    ob.hide_render = False
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.clear()
    ob.data.materials.append(k.shine("punch", "leather", "#1F3FD0"))
    ob.rotation_euler = (Matrix.Rotation(math.radians(-62), 3, "Z") @ Matrix.Rotation(math.radians(-14), 3, "X")).to_euler()
    k.render(os.path.join(PORTRAITS, "glove.png"), (0, 0.3, -5), (-0.01, -0.005, 0), 5.2, (384, 384), clear=True)


def main(flags):
    if "--preview" in flags:
        preview()
    if "--portraits" in flags:
        portraits()
    if "--export" in flags:
        pieces = build()
        k.export(list(pieces.values()), "RingBoxers.fbx")
