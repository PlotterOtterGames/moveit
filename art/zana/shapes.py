"""What Zana!'s models are made of (2026-12-25): curves, locks of hair, petals, limbs, hands, things laid on a skin. Unity's coordinates (art/vrapo/vk.py): x to the figure's right hand, y up, z where it looks;
metres. Everything is a low clean cage (that's what the game draws; Blender smooths it with a live Subdivision) and says what it hangs on (`tag`)."""
import math

from mathutils import Matrix, Vector

import vk
from vk import U, ease, mix

TAU = math.tau
V = Vector
UP = V((0, 1, 0))
SIGNS = {"dash": "#3E7FE6", "bar": "#F0563F", "vee": "#13A79B", "roof": "#F59E16", "ring": "#E8609A", "bolt": "#7A5BD8"}


def lerp(a, b, t):
    return a + (b - a) * t


def curve(stops, t):
    """Between (t, value) stops, eased."""
    if t <= stops[0][0]:
        return stops[0][1]
    for (a, x), (b, y) in zip(stops, stops[1:]):
        if t <= b:
            k = (t - a) / max(1e-9, b - a)
            return x + (y - x) * (0.5 * k + 0.5 * ease(k))
    return stops[-1][1]


def straight(stops, y):
    if y <= stops[0][0]:
        return stops[0][1]
    for (a, u), (b, v) in zip(stops, stops[1:]):
        if y <= b:
            return u + (v - u) * (y - a) / (b - a)
    return stops[-1][1]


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


def along(P, n):
    """n + 1 places at even distances along a line of points."""
    L = [0.0]
    for a, b in zip(P, P[1:]):
        L.append(L[-1] + (b - a).length)
    out, j = [], 0
    for i in range(n + 1):
        x = L[-1] * i / n
        while j < len(P) - 2 and L[j + 1] < x:
            j += 1
        out.append(P[j].lerp(P[j + 1], min(1.0, (x - L[j]) / max(1e-9, L[j + 1] - L[j]))))
    return out


def oval(w, h, n=24, k=2.0, turn=0.0):
    out = []
    ct, st = math.cos(turn), math.sin(turn)
    for i in range(n):
        c, s = math.cos(TAU * i / n), math.sin(TAU * i / n)
        x, y = math.copysign(abs(c) ** (2 / k), c) * w, math.copysign(abs(s) ** (2 / k), s) * h
        out.append((x * ct - y * st, x * st + y * ct))
    return out


def star(r, k=0.46, n=5, turn=math.pi / 2):
    return [(math.cos(turn + math.pi * i / n) * r * (1 if i % 2 == 0 else k), math.sin(turn + math.pi * i / n) * r * (1 if i % 2 == 0 else k)) for i in range(n * 2)]


def hexa(c):
    return "#%02X%02X%02X" % tuple(int(round(255 * max(0, min(1, v)))) for v in c)


def frames(P, face):
    """At every point: the way across and the way out, `face` a direction or a function (t, point)."""
    out, n = [], len(P)
    for i in range(n):
        t = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
        f = V(face(i / max(1, n - 1), P[i])) if callable(face) else V(face)
        nn = (f - t * f.dot(t)).normalized()
        out.append((P[i], t.cross(nn), nn))
    return out


def blade(p, pts, normals, widths, thick, stuff, around=8, tag=None, paint=None, flat=1.0, caps=True, sway=0.0):
    """A flat, round-edged strip, its face toward `normals`."""
    P, rows = [V(q) for q in pts], []
    n = len(P)
    for i in range(n):
        t = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
        nn = V(normals[i]) if not isinstance(normals, Vector) else normals
        nn = (nn - t * nn.dot(t)).normalized()
        side = t.cross(nn)
        w, h = widths[i], thick[i] if isinstance(thick, (list, tuple)) else thick
        row = []
        for j in range(around):
            a = TAU * (j + 0.5) / around
            c, s = math.cos(a), math.sin(a)
            row.append(tuple(P[i] + side * math.copysign(abs(c) ** flat, c) * w + nn * s * h))
        rows.append(row)
    p.rows(rows, stuff, tag=tag, cap0=caps, cap1=caps, paint=paint, sway=sway)


def lock(p, pts, face, wide, thick, stuff, paint, wd, tag, steps=2, around=10, groove=0.13):
    """A lock of hair: full, every other column a little in (its strands), closing in a point. paint(q, n, t, in a groove)."""
    P = catmull(pts, steps)
    rows, n = [], len(P)
    for i, (c, side, nn) in enumerate(frames(P, face)):
        k = curve(wd, i / (n - 1))
        w, h = max(0.0008, wide * k), max(0.0008, thick * k)
        rows.append([tuple(c + (side * math.cos(TAU * (j + 0.5) / around) * w + nn * math.sin(TAU * (j + 0.5) / around) * h) * (1 - groove * (j % 2))) for j in range(around)])
    p.rows(rows, stuff, tag=tag, paint=vk.over(stuff, lambda q, m, i, j: paint(q, m, i / (n - 1), j % 2)))


def petal(p, pts, face, wide, wd, stuff, colours, tag=None, cup=0.35, thick=0.004, steps=2, half=2):
    """A thin petal or leaf, hollow across, both its sides made. colours(t along, x across -1 .. 1, the side one sees) -> its colour."""
    P = catmull(pts, steps)
    rows, n, m = [], len(P), half * 2
    for i, (c, side, nn) in enumerate(frames(P, face)):
        w = max(0.0010, wide * curve(wd, i / (n - 1)))
        th = min(thick, w * 0.5)
        row = []
        for k in list(range(m + 1)) + list(range(m - 1, 0, -1)):
            x, s = -1 + 2 * k / m, 1 if len(row) <= m else -1
            row.append(tuple(c + side * x * w + nn * (-cup * w * x * x + s * th * math.sqrt(max(0.0, 1 - x * x)))))
        rows.append(row)
    p.rows(rows, stuff, tag=tag, paint=vk.over(stuff, lambda q, nn, i, j: colours(i / (n - 1), -1 + 2 * (j if j <= m else 2 * m - j) / m, j <= m)))


def two(root, tip, edge=None, vein=None):
    """A petal's paint: from its root to its tip, its edge and middle in colours of their own."""
    def rule(t, x, front):
        c = mix(root, tip, ease(t))
        if vein:
            c = mix(c, vein, 0.55 * (1 - abs(x)) ** 2 * (1 - t))
        if edge:
            c = mix(c, edge, 0.70 * ease((abs(x) - 0.45) / 0.55) + 0.5 * ease((t - 0.75) / 0.25))
        return c
    return rule


ROUND = [(0, 0.42), (0.35, 0.82), (0.70, 1.0), (0.90, 0.70), (1, 0.12)]
SHARP = [(0, 0.45), (0.35, 0.95), (0.60, 1.0), (0.85, 0.50), (1, 0.02)]


def limb(p, joints, radii, stuff, paint=None, around=10, steps=3, tag=None, caps=True):
    """An arm, a leg, a root through its joints: radii [(t, r)]. Returns the line it follows."""
    P = catmull(joints, steps)
    n = len(P)
    p.tube([tuple(q) for q in P], [curve(radii, i / (n - 1)) for i in range(n)], stuff, around, paint=paint, tag=tag, caps=caps)
    return P


def hand(p, at, d, palm, stuff, paint=None, tag=None, k=1.0, curl=0.22):
    """A slender hand: d along it, palm the way its palm looks."""
    d = V(d).normalized()
    f = V(palm)
    f = (f - d * f.dot(d)).normalized()
    u = d.cross(f)
    w = V(at)
    rows = []
    for t, wide, thick in ((-0.012, 0.0150, 0.0145), (0.010, 0.0180, 0.0130), (0.032, 0.0245, 0.0118), (0.054, 0.0230, 0.0095)):
        rows.append([tuple(w + d * t * k + u * math.cos(TAU * (j + 0.5) / 8) * wide * k + f * math.sin(TAU * (j + 0.5) / 8) * thick * k) for j in range(8)])
    p.rows(rows, stuff, paint=paint, tag=tag)
    for o, long, r, c in ((0.0175, 0.050, 0.0070, 0.6), (0.0060, 0.057, 0.0074, 0.9), (-0.0060, 0.053, 0.0071, 1.1), (-0.0172, 0.043, 0.0064, 1.4)):
        q = [w + d * 0.048 * k + u * o * k]
        e = (d + u * o * 6.0).normalized()
        for i in range(1, 4):
            b = curl * c * i * 0.55
            q.append(q[-1] + (e * math.cos(b) + f * math.sin(b)) * long * k / 3)
        p.tube([tuple(x) for x in q], [r * k, r * k * 1.02, r * k * 0.88, r * k * 0.45], stuff, 6, paint=paint, tag=tag)
    a = w + d * 0.012 * k + u * 0.013 * k + f * 0.003 * k
    e = (d * 0.72 + u * 0.66 + f * 0.30).normalized()
    p.tube([tuple(a), tuple(a + e * 0.022 * k), tuple(a + (e + d * 0.45).normalized() * 0.046 * k)], [0.0088 * k, 0.0080 * k, 0.0038 * k], stuff, 6, paint=paint, tag=tag)


def jewel(p, at, n, outline, stuff, thick=0.006, up=UP, tag=None, paint=None):
    """A flat ornament at a place, looking along n."""
    n = V(n).normalized()
    e2 = (V(up) - n * V(up).dot(n)).normalized()
    e1 = e2.cross(n)
    at = V(at)
    rows = [[tuple(at + (e1 * x + e2 * y) * k + n * h) for x, y in outline] for k, h in ((0.92, -thick * 0.5), (1.0, thick * 0.1), (0.55, thick))] + [[tuple(at + n * thick * 1.2)]]
    p.rows(rows, stuff, tag=tag, paint=paint)


def ringed(profile, n=20):
    """Rows round the upright: profile [(height, half its width, half its depth, how far ahead)]."""
    return [[(math.cos(TAU * j / n) * w, y, math.sin(TAU * j / n) * d + o) for j in range(n)] for y, w, d, o in profile]


# ------------------------------------------------------------------------------------------------ things laid on a skin

class Ball:
    """A round part of somebody (an egg, turned): things can be put on it."""

    def __init__(self, at, r, turn=None):
        self.at, self.r, self.m = V(at), V(r), turn or Matrix.Identity(3)

    def on(self, x, y, off=0.0):
        """The place on its front at (x, y) from its middle, and which way it faces."""
        a, b, c = self.r
        z = c * math.sqrt(max(0.02, 1 - (x / a) ** 2 - (y / b) ** 2))
        n = (self.m @ V((x / a ** 2, y / b ** 2, z / c ** 2))).normalized()
        return self.at + self.m @ V((x, y, z)) + n * off, n

    def egg(self, p, stuff, around=14, along=10, tag=None, paint=None):
        p.egg(tuple(self.at), tuple(self.r), stuff, turn=self.m, around=around, along=along, tag=tag, paint=paint)

    def patch(self, p, outline, at, stuff, lift=0.002, dome=0.004, tag=None, paint=None, turn=0.0):
        """An outline [(x, y) ...] round its middle `at`, lying on it."""
        rows = []
        for r, up in ((1.0, -0.005), (0.97, lift), (0.75, lift + dome * 0.6), (0.0, lift + dome)):
            rows.append([tuple(self.on(at[0] + x * r, at[1] + y * r, up)[0]) for x, y in (outline if r else [(0, 0)])])
        p.rows(rows, stuff, tag=tag, cap0=False, cap1=False, paint=paint, out=lambda c: c - U(self.at))

    def line(self, p, pts, width, stuff, lift=0.003, tag=None, ends=0.45):
        n = len(pts) - 1
        w = [(width(i / n) if callable(width) else width * (ends + (1 - ends) * math.sin(math.pi * i / n) ** 0.6)) for i in range(n + 1)]
        q = [self.on(x, y, lift) for x, y in pts]
        blade(p, [a for a, _ in q], [b for _, b in q], w, [v * 0.6 for v in w], stuff, 6, tag)

    def eyes(self, p, x, y, w, h, tag=None, glad=False, line="Folk Line"):
        for s in (-1, 1):
            if glad:
                self.line(p, [(s * x - w, y - h * 0.3), (s * x - w * 0.6, y + h * 0.3), (s * x, y + h * 0.5), (s * x + w * 0.6, y + h * 0.3), (s * x + w, y - h * 0.3)], w * 0.24, "Folk Eye", tag=tag)
                continue
            self.patch(p, oval(w, h, 16, 2.1), (s * x, y), "Folk Eye", 0.0015, w * 0.14, tag)
            self.patch(p, oval(w * 0.34, h * 0.32, 10), (s * x - w * 0.26, y + h * 0.36), "Folk Glint", 0.0015 + w * 0.17, w * 0.05, tag)
            self.patch(p, oval(w * 0.17, h * 0.15, 8), (s * x + w * 0.32, y - h * 0.42), "Folk Glint", 0.0015 + w * 0.15, w * 0.04, tag)

    def cheeks(self, p, x, y, w, h, tag=None):
        for s in (-1, 1):
            self.patch(p, oval(w, h, 12), (s * x, y), "Folk Blush", 0.0004, 0.0012, tag)
