"""Boks!'s arena as code (2026-12-17), after Wii Sports': a pale blue canvas bright in its middle, four ropes, padded corner
posts that shine, and a dark hall where the people are, row over row into the black. All its light is in the corners' colours:
nothing here is lit by the game. The ring's middle is the origin, the person's side -z; sizes are Wii's (docs/wii-boxing.md).

Pieces: Ring (canvas, logo, apron), Posts (the red one), PostPale / PostBlue (the far left corner), PostsNear, Ropes, RopesNear, Hall (floor, fence, stands, roof), Lamps (glows),
Crowd_Back / _Left / _Right (uv = a small face's tile, uv2 = who moves when, how much)."""
import math
import os
import random
import sys
import types

from mathutils import Vector

import common as k
from common import Piece, own

sys.path.insert(0, os.path.join(k.REPO, "tools", "branding"))
if "PIL" not in sys.modules:  # the logo's shapes come from tools/branding/logo.py, which also draws pictures; Blender has no PIL
    pil = sys.modules["PIL"] = types.ModuleType("PIL")
    pil.Image = pil.ImageDraw = None

HALF = 3.6
ROPES = [(1.335, "#C8232B"), (1.02, "#F2F3F5"), (0.70, "#2A2FC4"), (0.385, "#F2F3F5")]
POST = 3.2
FENCE = 11.2


def mix(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(x + (y - x) * t for x, y in zip(k.rgb(a) if isinstance(a, str) else a, k.rgb(b) if isinstance(b, str) else b))


def times(c, m):
    c = k.rgb(c) if isinstance(c, str) else c
    m = m if isinstance(m, tuple) else (m, m, m)
    return tuple(x * y for x, y in zip(c, m))


def step(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---- the ring

_cloud = random.Random(5)
CLOUD = [[_cloud.random() for _ in range(40)] for _ in range(40)]


def cloud(x, z):
    """A soft blotch, -1 .. 1: cloth that has been boxed on."""
    v, amp = 0.0, 1.0
    for f in (0.9, 2.1):
        u, w = (x + 20) * f, (z + 20) * f
        i, j = int(u), int(w)
        a, b = step(0, 1, u - i), step(0, 1, w - j)
        g = lambda p, q: CLOUD[p % 40][q % 40]
        v += amp * ((g(i, j) * (1 - a) + g(i + 1, j) * a) * (1 - b) + (g(i, j + 1) * (1 - a) + g(i + 1, j + 1) * a) * b - 0.5)
        amp *= 0.6
    return v


def canvas_colour(x, z):
    r = math.hypot(x, z)
    c = mix("#DCEFF6", "#B4D3DE", step(0.4, 2.6, r))
    c = mix(c, "#7FAEBF", step(2.2, 4.4, r))
    edge = max(abs(x), abs(z))
    c = times(c, 1 - 0.30 * step(2.75, 3.12, edge) * (1 - 0.55 * step(3.12, 3.45, edge)))  # the ropes' soft shadow
    return times(c, 1 + 0.050 * cloud(x, z))


def ring():
    p = Piece("Ring")
    n = 44
    at = [-HALF + 2 * HALF * i / n for i in range(n + 1)]
    rows = [[(x, 0, z) for x in at] for z in at]
    p.grid(rows, lambda i, j: own(canvas_colour(at[j], at[i])), out=(0, -1, 0))
    logo(p)
    # the apron: a dark blue skirt with a pale hem
    for s in range(4):
        c, d = math.cos(math.pi / 2 * s), math.sin(math.pi / 2 * s)

        def w(u, y, r):
            return (u * c + r * d, y, -u * d + r * c)
        rows = [[w(u, y, r) for u in (-r, 0, r)] for y, r in ((0, HALF), (-0.02, HALF + 0.03), (-0.12, HALF + 0.03), (-0.121, HALF + 0.03), (-1.0, HALF + 0.05))]
        p.grid(rows, lambda i, j: own(k.rgb("#8FB7C6") if i < 3 else mix("#20356E", "#0D1533", (i - 3) / 1)), out=(0, -0.5, 0))
    return p.finish(sharp=30)


def flat_strokes(p, els, place, colour, facing, step_deg, longest=None):
    """The brand's strokes and dots as flat shapes: place(x, y) -> Unity, colour(point), facing = a Blender direction."""
    import logo as brand

    def flat(pts):
        q = [place(*a) for a in pts]
        f = p.bm.faces.new([p.bm.verts.new(k.U(a)) for a in q])
        for loop, a in zip(f.loops, q):
            p.paint(loop, colour(a))
        f.normal_update()
        if f.normal.dot(facing) < 0:
            f.normal_flip()
    h = brand.HALF
    for e in els:
        if isinstance(e, brand.Dot):
            m = max(12, int(250 / step_deg))
            flat([(e.cx + e.r * math.cos(a * 2 * math.pi / m), e.cy + e.r * math.sin(a * 2 * math.pi / m)) for a in range(m)])
            continue
        pts = e.points(step_deg)
        closed = math.dist(pts[0], pts[-1]) < 1e-3
        if longest:  # long straight strokes get corners on the way: the light on the canvas changes along them
            fine = [pts[0]]
            for a, b in zip(pts, pts[1:]):
                m = max(1, int(math.dist(a, b) / longest))
                fine += [(a[0] + (b[0] - a[0]) * i / m, a[1] + (b[1] - a[1]) * i / m) for i in range(1, m + 1)]
            pts = fine
        side = []
        for i in range(len(pts)):
            a = pts[i - 1] if i else (pts[-2] if closed else pts[0])
            b = pts[i + 1] if i < len(pts) - 1 else (pts[1] if closed else pts[-1])
            dx, dy = b[0] - a[0], b[1] - a[1]
            m = math.hypot(dx, dy) or 1
            side.append((-dy / m * h, dx / m * h))
        for i in range(len(pts) - 1):
            (x, y), (u, v), (a, b), (c, d) = pts[i], pts[i + 1], side[i], side[i + 1]
            flat([(x + a, y + b), (u + c, v + d), (u - c, v - d), (x - a, y - b)])
        if not closed:
            for end, (nx, ny), s in ((pts[0], side[0], 1), (pts[-1], side[-1], -1)):
                a0 = math.atan2(ny, nx)
                flat([(end[0] + h * math.cos(a0 + s * math.pi * i / 10), end[1] + h * math.sin(a0 + s * math.pi * i / 10)) for i in range(11)])


def logo(p):
    """The wordmark on the canvas, read from the person's side: as flat shapes, so its edges stay sharp however near."""
    import logo as brand
    els, (x0, y0, x1, y1) = brand.wordmark()
    size = 4.5 / (x1 - x0)
    mx, my = (x0 + x1) / 2, (y0 + y1) / 2
    flat_strokes(p, els, lambda x, y: ((x - mx) * size, 0.004, (y - my) * size - 0.10),
                 lambda q: own(times(canvas_colour(q[0], q[2]), (0.865, 0.815, 0.800))), Vector((0, 0, 1)), 9.0, 0.5)


def post(p, sx, sz, colour):
    """A corner: a fat post, the pad before it, four arms that hold the ropes."""
    c = own(colour)
    deep = own(times(colour, 0.55))
    x, z = sx * POST, sz * POST
    p.lathe([(0.0, 0.215), (0.025, 0.215), (0.030, 0.165), (0.05, 0.150), (1.66, 0.150), (1.70, 0.140), (1.725, 0.110), (1.735, 0.0005)], c, around=20, at=(x, 0, z))
    # the pad, across the corner
    inward = Vector((-sx, 0, -sz)).normalized()
    along = Vector((inward.z, 0, -inward.x))
    mid = Vector((x, 0, z)) + inward * 0.36
    w, d, r = 0.265, 0.085, 0.05
    outline = []
    for cx, cy, a0 in ((w - r, d - r, 0), (-w + r, d - r, 90), (-w + r, -d + r, 180), (w - r, -d + r, 270)):
        for i in range(5):
            a = math.radians(a0 + 90 * i / 4)
            outline.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    rows = []
    for y, g in ((0.205, 0.93), (0.22, 1.0), (0.85, 1.0), (1.49, 1.0), (1.505, 0.93)):
        rows.append([tuple(mid + along * (u * (1 if g == 1 else 0.975)) + inward * (v * g) + Vector((0, y, 0))) for u, v in outline])
    p.grid(rows, c, around=True, out=tuple(mid + Vector((0, 0.9, 0))), cap0=True, cap1=True)
    for y, _ in ROPES:
        p.tube([tuple(Vector((x, y, z)) + inward * 0.10), tuple(Vector((x, y, z)) + inward * 0.30)], 0.042, deep, around=10)
        for s in (-1, 1):
            a = Vector((x, y, z)) + inward * 0.20
            b = a + Vector((-sx if s < 0 else 0, 0, -sz if s > 0 else 0)) * 0.20
            p.tube([tuple(a), tuple(b)], 0.030, deep, around=8)
    return mid, along, inward


def mark(p, mid, along, inward, colour):
    """The little cheering figure of the logo on a pad."""
    import logo as brand
    els, (x0, y0, x1, y1) = brand.figure_only()
    size = 0.25 / (y1 - y0)
    mx = (x0 + x1) / 2
    flat_strokes(p, els, lambda x, y: tuple(mid + along * ((x - mx) * size) + Vector((0, 1.17 + (y - y0) * size, 0)) + inward * 0.0875),
                 lambda q: own(colour), k.U(tuple(inward)), 12.0)


RED, BLUE, PALE = "#C01F26", "#2233B8", "#E9ECEF"


def posts(name, corners):
    p = Piece(name)
    for sx, sz, c in corners:
        m = post(p, sx, sz, c)
        mark(p, *m, "#B9BFC6" if c == PALE else "#F4F5F7")
    return p.finish(sharp=45)


def ropes(near):
    p = Piece("RopesNear" if near else "Ropes")
    a = POST - 0.12
    sides = [((-a, -a), (a, -a))] if near else [((-a, -a), (-a, a)), ((-a, a), (a, a)), ((a, a), (a, -a))]
    for (x0, z0), (x1, z1) in sides:
        for y, c in ROPES:
            pts = [(x0 + (x1 - x0) * i / 14, y - 0.030 * math.sin(math.pi * i / 14), z0 + (z1 - z0) * i / 14) for i in range(15)]
            p.tube(pts, 0.024, own(c), around=8, caps=False)
        # a strap that keeps them apart, half way
        mx, mz = (x0 + x1) / 2, (z0 + z1) / 2
        t = Vector((x1 - x0, 0, z1 - z0)).normalized()
        n = Vector((t.z, 0, -t.x))
        rows = [[tuple(Vector((mx, y, mz)) + t * u + n * v) for u, v in ((-0.032, -0.028), (0.032, -0.028), (0.032, 0.028), (-0.032, 0.028))] for y in (0.30, 1.375)]
        p.grid(rows, own("#E4E7EA"), around=True, out=(mx, 0.8, mz), cap0=True, cap1=True)
    return p.finish(sharp=50)


# ---- the hall

# the people are half as big again as the boxers and few, the light falls off fast: the eye stays in the ring (Wii's)
ROWS = 8
BIG = 1.5
RISE, DEEP, FIRST, PIT = 0.95, 1.22, 11.55, -1.95
LIGHT = [0.94, 0.60, 0.33, 0.19, 0.115, 0.075, 0.055, 0.045]


def wide(row):
    return 8.0 + DEEP * row


def spot(side):
    """Stand `side`'s frame: along, up, outward -> the hall."""
    if side == 0:
        return lambda u, y, r: (u, y, r)
    if side < 0:
        return lambda u, y, r: (-r, y, u)
    return lambda u, y, r: (r, y, -u)


def feet(row):
    return PIT + RISE * row


def toward(p):
    """A way out for faces that must be seen from the ring (from a little over its middle)."""
    c = k.U(p)
    return lambda mid: c - mid


RINGSIDE = (0, 3.0, 0)


def hall():
    p = Piece("Hall")
    # the floor round the ring
    n = 10
    at = [-13 + 26 * i / n for i in range(n + 1)]

    def ground(i, j):
        r = max(abs(at[i]), abs(at[j]))
        return own(mix("#33403A", "#141A18", step(3.5, 11, r)))
    p.grid([[(x, -1.9, z) for x in at] for z in at], ground, out=(0, -5, 0))
    for side in (0, -1, 1):
        w = spot(side)
        dim = 1.0 if side == 0 else 0.8
        # the rows: a riser, a bench's bright edge, its top
        seg = 8
        for row in range(ROWS):
            y, r, half, l = feet(row), FIRST + DEEP * row, wide(row), LIGHT[row] * dim
            us = [-half + 2 * half * i / seg for i in range(seg + 1)]
            fall = lambda u: 1 - 0.35 * step(0.35, 1.0, abs(u) / half)
            prof = [(y - RISE if row else y - 0.1, r - 0.02, "#4B4642"), (y - 0.12, r - 0.02, "#7E7873"), (y - 0.115, r - 0.05, "#8F8984"), (y, r - 0.05, "#A49E98"), (y + 0.002, r + 0.40, "#7C7671"),
                    (y + 0.001, r + DEEP, "#2A2623")]
            p.grid([[w(u, a, b) for u in us] for a, b, _ in prof], lambda i, j: own(times(prof[i][2], l * fall(us[j]))), out=toward((0, 30, 0)))
        # the walls where the stand ends, cut on the diagonal, pale
        for s in (-1, 1):
            a, b, top = [], [], []
            for row in (0, 2, 5, ROWS):
                l = LIGHT[min(row, ROWS - 1)] * dim
                u, r, y = s * (wide(row) + 0.02), FIRST + DEEP * row - 0.1, feet(row)
                a.append((w(u, y + 0.42, r), l))
                b.append((w(u, -1.9 if row == 0 else y - 1.4, r), l))
                top.append(w(u + 0.34 * s, y + 0.42, r))
            outer = [w(s * (wide(row) + 0.36), -1.9 if row == 0 else feet(row) - 1.4, FIRST + DEEP * row - 0.1) for row in (0, 2, 5, ROWS)]
            p.grid([[q for q, _ in a], top], lambda i, j: own(times("#B3A083", a[j][1] * 0.85)), out=(0, -50, 0))
            p.grid([top, outer], lambda i, j: own(times("#8C7B62" if i == 0 else "#3C3428", a[j][1] * 0.7)), out=w(0, 0, 14))
            p.grid([[a[0][0], top[0]], [b[0][0], outer[0]]], lambda i, j: own(times("#A08E72", (0.9 if i == 0 else 0.4) * dim)), out=toward(RINGSIDE))
        # the fence before the first row: a rail, a foot and thin bars
        half = wide(0) + 0.4
        bar, rail = "#33504F", "#5E8583"
        for y0, y1, c in ((-0.86, -0.78, rail), (-1.60, -1.55, bar)):
            rows = [[w(u, y, r) for u in (-half, half)] for y, r in ((y0, FENCE), (y1, FENCE), (y1 + 0.001, FENCE + 0.06))]
            p.grid(rows, own(times(c, dim)), out=toward((0, 12, 0)))
        count = int(half * 2 / 0.30)
        for i in range(count + 1):
            u = -half + 2 * half * i / count
            fat = 0.05 if i % 6 == 0 else 0.020
            p.grid([[w(u - fat, y, FENCE + 0.01), w(u + fat, y, FENCE + 0.01)] for y in (-1.9, -0.82)], lambda a, b: own(times(bar, dim * (0.6 if a == 0 else 1.0))), out=toward(RINGSIDE))
        # over the last row: the hall's dark wall
        half, r, y = wide(ROWS - 1) + 1.2, FIRST + DEEP * ROWS, feet(ROWS - 1)
        p.grid([[w(u, yy, r + e) for u in (-half - 4, 0, half + 4)] for yy, e in ((y - 1, 0), (y + 2.4, 0), (y + 8, -1.5))], lambda i, j: own(("#0B0908", "#14100D", "#090706")[i]), out=toward(RINGSIDE))
    # the roof: a dark round dome, ribs in it, and black behind everything
    m = 24
    rings = []
    for r, y in ((30, 9), (26, 12.5), (18, 15.5), (8, 17), (0.01, 17.2)):
        rings.append([(r * math.sin(2 * math.pi * j / m), y, r * math.cos(2 * math.pi * j / m)) for j in range(m)])
    p.grid(rings, lambda i, j: own(times("#1E1813", (0.35, 0.55, 0.85, 1.1, 1.2)[i] * (1.0 if j % 2 else 0.62))), around=True, out=toward(RINGSIDE))
    p.grid([[(31 * math.sin(2 * math.pi * j / m), y, 31 * math.cos(2 * math.pi * j / m)) for j in range(m)] for y in (-2, 9.4)], own("#060505"), around=True, out=toward(RINGSIDE))
    truss(p)
    screens(p)
    return p.finish(sharp=40)


LAMP_Y, LAMP_R = 5.0, 5.2


def truss(p):
    """The square of girders over the ring that carries the lamps."""
    c = own("#1B1A1C")
    r = LAMP_R
    for a, b in (((-r, r), (r, r)), ((-r, -r), (-r, r)), ((r, r), (r, -r))):
        for dy in (0.0, 0.62):
            p.grid([[(x, LAMP_Y + 0.25 + dy + q, z) for x, z in (a, b)] for q in (0, 0.07)], c, out=toward(RINGSIDE))
        n = 14
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            y0, y1 = (0.27, 0.66) if i % 2 else (0.66, 0.27)
            q = lambda t, y: (a[0] + (b[0] - a[0]) * t, LAMP_Y + 0.04 + y, a[1] + (b[1] - a[1]) * t)
            p.grid([[q(t0, y0), q(t1, y1)], [q(t0, y0 + 0.05), q(t1, y1 + 0.05)]], c, out=toward(RINGSIDE))


def lamp_places():
    out = []
    for side in (0, -1, 1):
        w = spot(side)
        for bank in (-1, 0, 1):
            for i in range(6):
                out.append(w(bank * 3.1 + (i - 2.5) * 0.42, LAMP_Y, LAMP_R))
    return out


def lamps():
    """What glows: added to the picture (black adds nothing)."""
    p = Piece("Lamps")
    for x, y, z in lamp_places():
        at = Vector((x, y, z))
        way = (Vector((0, 1.0, -3)) - at).normalized()
        s = way.cross(Vector((0, 1, 0))).normalized()
        u = s.cross(way)
        for r0, r1, c0, c1 in ((0.0, 0.150, (1, 1, 1), (1.0, 0.98, 0.92)), (0.150, 0.46, (0.34, 0.32, 0.26), (0, 0, 0))):
            rows = [[tuple(at + (s * math.cos(2 * math.pi * j / 12) + u * math.sin(2 * math.pi * j / 12)) * max(r, 0.001) + way * 0.02) for j in range(12)] for r in (r0, r1)]
            p.grid(rows, lambda i, j: own(c0 if i == 0 else c1), around=True, out=toward((0, 1.0, -3)))
        # its light falling through the dust
        down = Vector((x * 0.80, y - 2.3, z * 0.80))
        a = [tuple(at - s * 0.16), tuple(at), tuple(at + s * 0.16)]
        b = [tuple(down - s * 0.5), tuple(down), tuple(down + s * 0.5)]
        p.grid([a, b], lambda i, j: own((0.115, 0.105, 0.080) if i == 0 and j == 1 else (0, 0, 0)), out=toward((0, 1.0, -3)))
    # little lamps far off under the roof
    rnd = random.Random(2)
    for side in (0, -1, 1):
        w = spot(side)
        for g in range(7):
            u0 = -15 + 5 * g + rnd.uniform(-1, 1)
            for i in range(6):
                at = Vector(w(u0 + (i % 3) * 0.85, 8.4 + (i // 3) * 1.0 + (i % 3) * 0.25, 23))
                s, u = Vector(w(1, 0, 0)), Vector((0, 1, 0))
                rows = [[tuple(at + s * math.cos(math.pi * j / 4) * r * 1.7 + u * math.sin(math.pi * j / 4) * r) for j in range(8)] for r in (0.001, 0.11, 0.26)]
                p.grid(rows, lambda a, b: own(((0.95, 0.93, 0.86), (0.55, 0.53, 0.46), (0, 0, 0))[a]), around=True, out=toward(RINGSIDE))
    return p.finish()


def screens(p):
    """Two big screens in the far corners, our name on them."""
    import logo as brand
    for s in (-1, 1):
        mid = Vector((s * 13.3, 4.7, 14.4))
        inward = Vector((-s * 0.62, -0.10, -0.78)).normalized()
        right = Vector((0, 1, 0)).cross(inward).normalized()  # to the right of somebody looking at it from the ring
        if right.x < 0:
            right = -right
        up = inward.cross(right)
        if up.y < 0:
            up = -up
        W, H = 3.1, 1.75

        def q(u, v, d=0.0):
            return tuple(mid + right * u + up * v + inward * d)
        p.grid([[q(u * (W + 0.16), v * (H + 0.16), -0.05) for u in (-1, 1)] for v in (-1, 1)], own("#0E0E10"), out=toward(RINGSIDE))
        pale = s < 0
        p.grid([[q(u * W, v * H) for u in (-1, -0.5, 0, 0.5, 1)] for v in (-1, 0, 1)],
               lambda i, j: own(times("#DDEBF2" if pale else "#1E57C8", 0.82 + 0.18 * (i == 1) - 0.05 * (j % 2))), out=toward(RINGSIDE))
        els, (x0, y0, x1, y1) = brand.wordmark()
        size = W * 1.55 / (x1 - x0)
        ink = own("#3F86C9" if pale else "#F2F7FA")
        flat_strokes(p, els, lambda x, y: q((x - (x0 + x1) / 2) * size, (y - (y0 + y1) / 2) * size, 0.02), lambda a: ink, k.U(tuple(inward)), 15.0)


# ---- the people

SKINS = ["#F0BE9A", "#E3A680", "#D8976E", "#F3C8A8", "#A86C48", "#7C4C32"]
CLOTHES = ["#D63B33", "#F0C22E", "#2F9B52", "#2F6FD0", "#7C43B4", "#F4F4F2", "#7A4A2C", "#EE7FA6", "#E98A2B", "#3DB5C4", "#24262C", "#8CCB3E"]
HAIRS = ["#2A201E", "#2A201E", "#4A3022", "#7A4A28", "#B98A48", "#C9C6C2", "#A0522A"]


def person(p, w, u, y, r, light, rnd, fine):
    """A cone of a body, a head, two round hands in the air before it: Wii's crowd, who are its players too."""
    import boxers
    skin, hair = rnd.choice(SKINS), rnd.choice(HAIRS)
    cloth = rnd.choice([c for c in CLOTHES if c not in p.worn[-5:]])  # (never the same colour twice side by side)
    p.worn.append(cloth)
    tile = rnd.randrange(16)
    girl = tile % 2 == 1
    if tile > 11 and not girl:
        hair = "#C9C6C2"
    size = BIG * rnd.uniform(0.94, 1.06)
    phase = rnd.random()
    turn = rnd.uniform(-0.18, 0.18)

    def put(x, yy, z):
        # its own frame (z = the way it looks, toward the ring; x its right) -> the hall
        c, s = math.cos(turn), math.sin(turn)
        x, z = x * c + z * s, -x * s + z * c
        return w(u - x * size, y + yy * size, r - z * size)

    def shade(colour, n, low=0.34):
        """The lamps over the ring: from before and above it."""
        d = n.y * 0.55 + n.z * 0.84
        l = low + (1.08 - low) * step(-0.35, 0.95, d)
        g = 0.16 * max(0.0, d) ** 14
        return (tuple(min(1, v * l * light + g * light) for v in k.rgb(colour)), light)  # (its alpha: the light on the painted face)

    def egg(at, rad, colour, around, along, move):
        rows, ns = [], []
        for i in range(along + 1):
            v = math.pi * i / along
            row, nr = [], []
            for j in range(around):
                a = 2 * math.pi * j / around + math.pi
                d = Vector((math.sin(a) * math.sin(v), math.cos(v), math.cos(a) * math.sin(v)))
                row.append(put(at[0] + d.x * rad[0], at[1] + d.y * rad[1], at[2] + d.z * rad[2]))
                nr.append(d)
            rows.append(row)
            ns.append(nr)
        return p.grid(rows, lambda i, j: shade(colour, ns[i][j % around]), around=True, out=put(*at), uv2=(phase, move))
    # the body
    n = 9 if fine else 6
    prof = [(0.0, 0.17), (0.34, 0.15), (0.62, 0.11), (0.78, 0.045)] if fine else [(0.0, 0.17), (0.55, 0.12), (0.78, 0.04)]
    rows = [[put(rr * math.sin(2 * math.pi * j / n), yy, rr * math.cos(2 * math.pi * j / n)) for j in range(n)] for yy, rr in prof]
    p.grid(rows, lambda i, j: shade(cloth, Vector((math.sin(2 * math.pi * j / n), 0.15, math.cos(2 * math.pi * j / n)))), around=True, out=put(0, 0.4, 0), uv2=(phase, 0.5))
    # the head, its face a small picture
    hy = 1.0
    cols, lines = (14, 9) if fine else (8, 5)
    grid, look, ns = [], [], []
    for i in range(lines + 1):
        row, rl, rn = [], [], []
        for j in range(cols + 1):
            a = 2 * math.pi * j / cols + math.pi
            x, yy, z = boxers.head_point(a, i / lines)
            row.append(put(x, hy + yy, z))
            deg = 360 * j / cols - 180
            rl.append((max(0.0, min(1.0, 0.5 + deg / 200)), (yy - boxers.HEAD_LOW) / (boxers.HEAD_HIGH - boxers.HEAD_LOW)))
            rn.append(Vector((x / 0.04, yy / 0.053, z / 0.034)).normalized())
        grid.append(row)
        look.append(rl)
        ns.append(rn)

    def uv(i, j):
        a, b = look[i][j]
        a, b = 0.02 + a * 0.96, 0.02 + b * 0.96
        return (tile % 4 + a) / 4, 1 - (tile // 4 + 1 - b) / 4
    p.grid(grid, lambda i, j: shade(skin, ns[i][j]), uv=uv, out=put(0, hy, 0), uv2=(phase, 1.0))
    # hair
    if tile != 6:
        m = 14 if fine else 8
        long_ = girl and tile % 4 == 1
        strands = []
        for j in range(m):
            a = 2 * math.pi * j / m + math.pi
            s = abs(math.atan2(math.sin(a), math.cos(a)))
            ve = boxers.v_at(0.12 - 0.17 * step(0.8, 1.5, s))
            pts = [boxers.head_point(a, ve * i / 3, 0.030 + 0.012 * (i == 2)) for i in range(4)]
            if long_ and s > 1.0:
                x, yy, z = pts[-1]
                pts[-1] = (x * 1.08, yy - 0.16, z * 1.08)
                pts.append((x * 0.86, yy - 0.14, z * 0.86))
            else:
                pts.append(boxers.head_point(a, ve, -0.005))
            strands.append(pts)
        p.grid([[put(q[i][0], hy + q[i][1], q[i][2]) for q in strands] for i in range(5)],
               lambda i, j: shade(hair, Vector(strands[j % m][min(i, 3)]).normalized(), 0.30), around=True, out=put(0, hy, 0), uv2=(phase, 1.0))
        if girl and not long_ and fine and tile % 3 == 0:
            for s in (-1, 1):
                egg((s * 0.20, hy + 0.13, -0.02), (0.075, 0.075, 0.07), hair, 8, 5, 1.0)
    if fine or rnd.random() < 0.35:
        up = rnd.uniform(0.0, 0.22)
        for s in (-1, 1):
            egg((s * rnd.uniform(0.24, 0.31), 0.56 + up, 0.17), (0.070, 0.066, 0.070), cloth, 7 if fine else 5, 4 if fine else 3, 2.0)


def crowd(side):
    p = Piece({0: "Crowd_Back", -1: "Crowd_Left", 1: "Crowd_Right"}[side])
    p.lit, p.worn = True, []
    rnd = random.Random(40 + side)
    w = spot(side)
    for row in range(6 if side == 0 else 4):
        half = wide(row) - 0.7
        seats = int(half * 2 / 1.02)
        for i in range(seats + 1):
            if rnd.random() > (0.66 if row < 3 else 0.5):
                continue
            u = -half + 2 * half * i / seats + rnd.uniform(-0.12, 0.12)
            person(p, w, u, feet(row), FIRST + DEEP * row + 0.40, LIGHT[row] * (1.0 if side == 0 else 0.8) * rnd.uniform(0.92, 1.0), rnd, row < (2 if side == 0 else 1))
    return p.finish(weld=0.00002)


PIECES = [ring, lambda: posts("Posts", [(1, 1, RED)]), lambda: posts("PostPale", [(-1, 1, PALE)]), lambda: posts("PostBlue", [(-1, 1, BLUE)]),
          lambda: posts("PostsNear", [(-1, -1, BLUE), (1, -1, PALE)]), lambda: ropes(False), lambda: ropes(True), hall, lamps, lambda: crowd(0), lambda: crowd(-1), lambda: crowd(1)]


def build():
    k.clear()
    obs = {}
    for f in PIECES:
        o = f()
        obs[o.name] = o
    return obs


def preview_material(name):
    stuff = "pad" if name.startswith(("Post", "Ropes")) else "plain"
    if name.startswith("Crowd"):
        return k.shine("crowd", "plain", lit_decal=True, decal=os.path.join(k.ART, "ring_crowd.png"), tile=(1, 1, 0, 0))
    return k.shine("arena-" + stuff, stuff)


def preview():
    import boxers
    pieces = boxers.build()
    for o in pieces.values():
        o.hide_render = True
    obs = {}
    for f in PIECES:
        o = f()
        obs[o.name] = o
        o.data.materials.clear()
        o.data.materials.append(preview_material(o.name))
    at = 1.6  # the fight's middle is this far before the ring's (Wii's)
    who = boxers.LOOKS[int(os.environ.get("WHO", "2"))]
    you = boxers.stand(pieces, boxers.LOOKS[0], (0, 0, -at - 0.99), 0, alpha=0.30, guard=((-0.28, 0.98, 0.31), (0.28, 0.98, 0.31)))
    them = boxers.stand(pieces, who, (0, 0, -at + 0.99), 180, guard=((-0.30, 0.80, 0.34), (0.30, 0.80, 0.34)))
    shots = os.environ.get("SHOTS", "fight,down,winner").split(",")
    for n in ("PostsNear", "RopesNear", "PostBlue"):
        obs[n].hide_render = True
    out = k.PREVIEWS
    if "fight" in shots:
        k.render(os.path.join(out, "fight.png"), (0.04, 1.30, -at - 3.35), (0.04, 1.30 - 0.154 * 5, -at - 3.35 + 0.988 * 5), 30, (1280, 720), "#000000")
    if "down" in shots:
        k.render(os.path.join(out, "down.png"), (0, 3.0, -at - 3.4), (0, 0.3, -at + 0.6), 30, (1280, 720), "#000000")
    for o in you + them:
        o.hide_render = True
    for n in ("PostsNear", "RopesNear"):
        obs[n].hide_render = False
    if "winner" in shots:
        pair = boxers.stand(pieces, boxers.LOOKS[0], (0, 0, -0.1), 180, guard=((-0.36, 0.72, 0.16), (0.30, 1.18, 0.14)))
        pair += boxers.stand(pieces, who, (1.55, 0, 2.0), 195, face=1, guard=((-0.22, 0.66, 0.16), (0.22, 0.66, 0.16)))
        k.render(os.path.join(out, "winner.png"), (0, 0.27, -2.75), (0, 0.27 + 0.21 * 4, -2.75 + 0.978 * 4), 45, (1280, 720), "#000000")
        for o in pair:
            o.hide_render = True
    if "wide" in shots:
        k.render(os.path.join(out, "wide.png"), (-9, 5.5, -11), (0, 0.6, 1), 45, (1280, 720), "#000000")


def main(flags):
    if "--preview" in flags:
        preview()
    if "--export" in flags:
        k.export(list(build().values()), "RingArena.fbx")
