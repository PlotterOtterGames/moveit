"""What stands on Yjet!'s planets (2026-12-24; the user: "i may have to fix by hand, so either dont introduce too many, or make no mistakes"): eight models and the launch star, no more. Each is as
simple as it can be: the crown of a tree is one closed surface, not a heap of balls; nothing small sticks out; everything reaches into the ground. The other planets' colours are not models: kit.COATS."""
import math

from mathutils import Vector

import vk
from kit import TAU, lump, melted, round_, turned
from vk import Cage, ramp, spot

UP = Vector((0, 1, 0))


def way(a):
    return Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))


def tree():
    p = Cage("Tree")
    p.tube([(0, -0.45, 0), (0, 0.0, 0), (0.04, 0.75, 0), (0.02, 2.0, 0)], [0.42, 0.31, 0.21, 0.18], "Bark", around=8, caps=False, paint=("bark", -0.3, 2.1))
    c = (0, 2.70, 0)
    heap = [((0, 2.72, 0), 1.10), ((0.86, 2.50, 0.22), 0.66), ((-0.80, 2.58, -0.32), 0.70), ((-0.22, 2.46, 0.86), 0.64), ((0.20, 2.50, -0.88), 0.64), ((0.30, 3.36, 0.18), 0.66), ((-0.42, 3.30, -0.12), 0.58)]
    lump(p, c, melted(c, heap, 0.035), 4, paint=lambda q, n, i, j: ramp("leaf", 0.12 + 0.50 * (q.y - 1.7) / 2.3 + 0.32 * max(0.0, n.y) + 0.04 * spot(q, 0.9, 2)), sway=0.35)
    return p.finish(1)


def pine():
    """Three bells, each hanging over the one below, and its trunk."""
    p = Cage("Pine")
    p.tube([(0, -0.45, 0), (0, 0.05, 0), (0, 0.9, 0)], [0.32, 0.23, 0.20], "Bark", around=8, caps=False, paint=("bark", -0.3, 1.2))
    for i, (y, r, h) in enumerate(((0.62, 1.22, 1.55), (1.52, 0.98, 1.45), (2.36, 0.72, 1.55))):
        prof = [(y + 0.22, 0.0), (y + 0.10, r * 0.62), (y, r * 0.90), (y + 0.05, r * 1.0), (y + 0.20, r * 0.94), (y + h * 0.45, r * 0.58), (y + h * 0.80, r * 0.24), (y + h * 0.95, r * 0.09), (y + h, 0.0)]
        p.rows(turned(prof, 16), "Main", paint=lambda q, n, a, b, y=y, h=h: ramp("pine", (0.0 if a < 2 else 0.12 if a == 2 else 0.95 - 0.62 * (q.y - y) / h) * 0.62 + 0.10 + 0.24 * q.y / 3.9), sway=0.10 + 0.08 * i)
    return p.finish(0)


def leaf(p, root, out, length, width, rise, droop):
    """A broad smooth leaf in an arc: a closed thin lens, folded a little along its rib."""
    out = Vector(out).normalized()
    side = UP.cross(out).normalized()
    root = Vector(root)
    mid = lambda t: root + out * length * (t - 0.16 * t ** 3) + UP * length * (rise * t - droop * t * t)
    rows, T = [], (0.0, 0.12, 0.28, 0.46, 0.64, 0.80, 0.92)
    for t in T:
        w = width * (math.sin(math.pi * (0.10 + 0.83 * t ** 0.85)) ** 0.8)
        f = (mid(t + 0.02) - mid(max(0.0, t - 0.02))).normalized()
        u = f.cross(side)
        u = u if u.y > 0 else -u
        c = mid(t)
        rows.append([tuple(c + side * w - u * w * 0.38), tuple(c + u * 0.035), tuple(c - side * w - u * w * 0.38), tuple(c - u * 0.03)])
    rows.append([tuple(mid(1.0))])
    along = list(T) + [1.0]
    p.rows(rows, "Main", paint=lambda q, n, i, j: ramp("palm", 0.16 + 0.66 * along[i] + (0.12 if j == 1 else -0.22 if j == 3 else 0.0)), sway=lambda q, n, i, j: 0.8 * along[i] ** 1.3)


def palm():
    p = Cage("Palm")
    h, lean = 3.3, 0.75
    c = lambda t: Vector((lean * t * t, h * t, 0))
    p.tube([(0, -0.45, 0)] + [tuple(c(t / 6)) for t in range(7)], [0.36, 0.26, 0.21, 0.19, 0.175, 0.165, 0.16, 0.17], "Bark", around=9, caps=False, paint=("bark", -0.4, h + 0.4), sway=lambda q, n, i, j: 0.04 * i)
    top = c(1)
    for k in range(8):
        a, b = 45 * k + 10, k % 2
        leaf(p, top + way(a) * 0.05, way(a), 2.05 if b else 1.85, 0.40, 0.62 if b else 0.95, 1.10 if b else 0.95)
    for k in range(3):
        p.egg(tuple(top + way(120 * k + 40) * 0.20 - UP * 0.16), (0.17, 0.18, 0.17), "Nut", around=9, along=6)
    return p.finish(0)


def cactus():
    p = Cage("Cactus")

    def body(pts, r, n):
        P = [Vector(q) for q in pts]
        d = (P[-1] - P[-2]).normalized()
        P += [P[-1] + d * r * k for k in (0.38, 0.70, 0.92, 1.0)]
        p.tube([tuple(q) for q in P], [r] * len(pts) + [r * 0.925, r * 0.715, r * 0.39, r * 0.10], "Main", around=n, groove=0.09, paint=lambda q, m, i, j: ramp("cactus", 0.10 + 0.27 * q.y + (0.09 if j % 2 == 0 else -0.07)))

    def arm(side, y, out, bend, top, r):
        """Out of the body, round a quarter, up."""
        body([(side * 0.12, y, 0), (side * (out - bend), y, 0)] + [(side * (out - bend + bend * math.sin(a)), y + bend * (1 - math.cos(a)), 0) for a in (math.pi / 2 * k / 5 for k in range(1, 6))] + [(side * out, top, 0)], r, 12)
    body([(0, -0.45, 0), (0, 0.6, 0), (0, 1.6, 0), (0, 2.42, 0)], 0.42, 16)
    arm(1, 1.10, 0.95, 0.42, 1.95, 0.24)
    arm(-1, 0.78, 0.88, 0.38, 1.45, 0.22)
    p.egg((0, 2.87, 0), (0.21, 0.13, 0.21), "Bloom", around=12, along=6)
    p.egg((0.95, 2.22, 0), (0.13, 0.08, 0.13), "Bloom", around=10, along=6)
    return p.finish(0)


def rock():
    """A boulder cut from a few soft planes."""
    p = Cage("Rock")
    c = Vector((0, 0.35, 0))
    cuts = [((0.22, 1.0, -0.10), 0.80), ((1.0, 0.30, 0.05), 0.92), ((-0.75, 0.75, -0.10), 0.92), ((0.10, 0.45, 1.0), 0.84), ((-0.30, 0.50, -0.95), 0.84), ((0.70, 0.60, -0.70), 0.96), ((-0.95, 0.05, 0.45), 0.94),
            ((0.70, 0.35, 0.80), 1.02), ((-0.85, 0.0, -0.75), 1.00), ((0.45, -0.1, -1.0), 0.98), ((-0.45, 0.25, 1.0), 0.98), ((0, -1, 0), 0.75)]
    N = [(Vector(a).normalized(), b) for a, b in cuts]
    reach = lambda d: sum((max(1e-3, d.dot(a)) / b) ** 22 for a, b in N) ** (-1 / 22)
    lump(p, c, reach, 7, paint=lambda q, n, i, j: ramp("stone", 0.05 + 0.34 * q.y / 1.1 + 0.55 * max(0.0, n.y) ** 1.5))
    return p.finish(0)


def crystal():
    """Four six-sided points out of one root, their faces flat."""
    p = Cage("Crystal")
    for k, (a, off, tall, r, lean) in enumerate(((0, 0.0, 2.7, 0.50, 0.05), (35, 0.50, 1.55, 0.34, 0.50), (160, 0.52, 1.85, 0.37, 0.42), (275, 0.50, 1.25, 0.32, 0.60))):
        o = way(a)
        d = Vector((o.x * lean, 1, o.z * lean)).normalized()
        u = d.orthogonal().normalized()
        w = d.cross(u)
        at = o * off
        ring = lambda h, s: [tuple(at + d * h + (u * math.cos(TAU * j / 6) + w * math.sin(TAU * j / 6)) * r * s) for j in range(6)]
        tone = [0.09 * math.sin(j * 2.4 + k) for j in range(6)]
        for q in p.rows([ring(-0.5, 0.80), ring(tall * 0.70, 1.0), [tuple(at + d * tall)]], "Main", cap0=False, paint=lambda q, n, i, j, tone=tone: ramp("violet", (0.0, 0.60, 1.0)[i] + tone[j % 6])):
            q.smooth = False
    return p.finish(0)


def mushroom():
    p = Cage("Mushroom")
    p.rows(turned(round_([(-0.45, 0.46), (0.05, 0.42), (0.75, 0.29), (1.45, 0.27), (1.80, 0.34)], 2), 14), "Stalk", cap0=False, cap1=False, paint=("stalk", -0.2, 1.8))
    prof = [(1.78, 0.0), (1.70, 0.45), (1.60, 0.90), (1.58, 1.14), (1.66, 1.25), (1.82, 1.24), (2.08, 1.08), (2.34, 0.78), (2.50, 0.42), (2.55, 0.0)]
    p.rows(turned(prof, 22), "Main", paint=lambda q, n, i, j: ramp("cap", 0.02 if i < 3 else 0.18 + 0.85 * (q.y - 1.6) / 0.95))
    # its spots lie on it: every corner is put on the cap's own surface, the middle a finger's breadth over it
    top = prof[4:]

    def on(a, s, lift):
        s = max(0.0, min(0.999, s)) * (len(top) - 1)
        i = int(s)
        (h0, r0), (h1, r1) = top[i], top[min(i + 1, len(top) - 1)]
        h, r = h0 + (h1 - h0) * (s - i), r0 + (r1 - r0) * (s - i)
        q = Vector((math.cos(a) * r, h, math.sin(a) * r))
        return q + (q - Vector((0, 1.45, 0))).normalized() * lift
    for a, s, r in ((-95, 0.42, 0.24), (-20, 0.36, 0.20), (50, 0.46, 0.23), (125, 0.38, 0.21), (195, 0.44, 0.22)):
        rows = []
        for q, lift in ((1.0, -0.03), (0.88, 0.022), (0.50, 0.040), (0.0, 0.046)):
            row = []
            for j in range(14 if q else 1):
                b = TAU * j / 14
                row.append(tuple(on(math.radians(a) + math.cos(b) * r * q / 1.08, s + math.sin(b) * r * q / 1.55, lift)))
            rows.append(row)
        p.rows(rows, "Spots", cap0=False, out=lambda c: c - Vector((0, 0, 1.45)))
    return p.finish(0)


def lollipop():
    """A swirl: its stripes run along the net itself, which winds as it goes in."""
    p = Cage("Lollipop")
    p.tube([(0, -0.45, 0), (0, 0.6, 0), (0, 1.75, 0)], 0.105, "Stick", around=9, caps=False)
    n, y = 32, 2.55
    side = [(0.0, 0.215), (0.10, 0.215), (0.22, 0.215), (0.36, 0.213), (0.50, 0.207), (0.64, 0.195), (0.78, 0.172), (0.90, 0.132), (0.98, 0.075), (1.02, 0.0)]
    rows = []
    for r, z in side:
        rows.append((r, -z))
    for r, z in side[-2::-1]:
        rows.append((r, z))
    R = [[(math.cos(TAU * j / n + 2.3 * (1 - r)) * r, y + math.sin(TAU * j / n + 2.3 * (1 - r)) * r, z) for j in range(n if r else 1)] for r, z in rows]
    p.rows(R, lambda i, j: "Main" if (j // 4) % 2 == 0 else "Sugar White", paint=lambda q, m, i, j: ramp("sweet", 0.5 + 0.42 * (q.y - y)))
    p.painted.discard("Sugar White")
    return p.finish(0)


def star(name="Star"):
    """The launch star: puffed up, rounded, with a face; a metre across."""
    p = Cage(name)
    n = 40
    out = []
    for k in range(n):
        a = TAU * k / n + math.pi / 2
        r = 0.335 + 0.215 * (0.5 + 0.5 * math.cos(5 * (a - math.pi / 2))) ** 1.25
        out.append((math.cos(a) * r, math.sin(a) * r))
    rows = [[(0, 0, -0.235)]]
    for s, z in ((0.30, -0.225), (0.62, -0.185), (0.88, -0.105), (1.0, 0.0), (0.88, 0.105), (0.62, 0.185), (0.30, 0.225)):
        rows.append([(x * s, y * s, z) for x, y in out])
    rows.append([(0, 0, 0.235)])
    p.rows(rows, "Star Skin", paint=lambda q, n, i, j: ramp("star", 0.62 + 0.55 * q.y + 0.25 * (abs(q.z) / 0.235 - 0.6)))
    for x in (-0.105, 0.105):
        p.egg((x, 0.055, -0.225), (0.040, 0.066, 0.022), "Star Eye", around=8, along=5)
        p.egg((x - 0.012, 0.083, -0.246), (0.014, 0.018, 0.008), "Star Glint", around=5, along=3)
        p.egg((x * 1.95, -0.035, -0.190), (0.040, 0.026, 0.014), "Star Blush", around=7, along=3)
    p.tube([(-0.045, -0.030, -0.236), (-0.022, -0.052, -0.240), (0.022, -0.052, -0.240), (0.045, -0.030, -0.236)], 0.0095, "Star Eye", around=5)
    return p.finish(0)


THINGS = {"Tree": tree, "Pine": pine, "Palm": palm, "Cactus": cactus, "Rock": rock, "Crystal": crystal, "Mushroom": mushroom, "Lollipop": lollipop, "Star": star}
