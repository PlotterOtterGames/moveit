"""Zana (2026-12-25, the user's choice of three): the fairy of the night sky. A high ponytail from midnight blue to pink tied with a golden star, a dress of blue and white points, white boots, wings like ice with
a violet rim. Slim and quick, about 1.55 tall, feet at 0, her arms held out and down.

Made as Dino and the paintbrush were: clean cages, a live Subdivision, every part closed, plain materials, in UNITY coordinates (shapes.py). MADE TO BE CHANGED BY HAND: this script makes zana.blend once (README.md).
Her wings are flat panes with a picture (tools/zana/wings.py)."""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402
from shapes import ROUND, SHARP, TAU, UP, V, along, blade, catmull, curve, frames, hand, hexa, jewel, lerp, limb, lock, oval, petal, ringed, star, straight, two  # noqa: E402
from vk import Cage, U, back, ease, mix  # noqa: E402

SKIN, WARM, SHADE = "#F6C7A6", "#EF8A82", "#CF8A6C"
HAIR = ("#2B2A86", "#6A49D8", "#FF8FD0", "#B9A4FF")            # its roots, its middle, its tips, the light on it
GOLD = "#FFD66B"
vk.COLOURS.update({
    "Zana Skin": "#FFFFFF", "Zana Hair": "#FFFFFF", "Zana Dress": "#FFFFFF", "Zana Boot": "#FFFFFF", "Zana Gold": GOLD, "Zana Iris": "#FFFFFF", "Zana Rim": hexa(mix("#3B2A9E", "#101030", 0.55)),
    "Zana White": "#FFFFFF", "Zana Pupil": "#1A1226", "Zana Glint": "#FFFFFF", "Zana Line": "#2A1626", "Zana Brow": "#2B2660", "Zana Shadow": hexa(mix(SKIN, "#7C6BF0", 0.42)), "Zana Lips": "#E8608C",
    "Zana Mouth": "#6B1F38", "Zana Teeth": "#FFFFFF", "Zana Tongue": "#F2788A",
})

# ------------------------------------------------------------------------------------------------ her head

HC = V((0, 1.372, 0.014))                                    # its middle, a little over the eyes
RX, RU, RD, RF, RB = 0.126, 0.148, 0.137, 0.113, 0.136


def head(d, off=0.0):
    """Her head's skin in the direction d from its middle: a round skull, full cheeks, a small chin."""
    d = V(d).normalized()
    h = math.hypot(d.x, d.z) + 1e-9
    hx, hz, s = d.x / h, d.z / h, d.y
    if s >= 0:
        ring, ry = math.sqrt(max(0.0, 1 - s * s)), RU
    else:
        ring, ry = max(0.0, 1 - abs(s) ** 2.05) ** (1 / 2.05), RD
    t = max(0.0, -s)
    p = V((hx * RX * ring, s * ry, hz * (RF if hz >= 0 else RB) * ring))
    p.x *= 1 - 0.27 * ease((t - 0.28) / 0.72) + 0.030 * math.exp(-((s + 0.30) / 0.22) ** 2) * ease(hz)
    if hz >= 0:
        p.z *= 1 + 0.05 * math.exp(-((s + 0.42) / 0.25) ** 2) * (1 - abs(hx) ** 2)
        p.z += 0.012 * math.exp(-((s + 0.93) / 0.16) ** 2) * hz
    else:
        p.z *= 1 - 0.42 * t * t
    return HC + p + p.normalized() * off


def on_face(x, y, off=0.0):
    """Her face at (x, y) from the head's middle, seen from in front: the place, and which way it faces."""
    d = V((x / RX, y / (RU if y >= 0 else RD), 1.0))
    d.z = math.sqrt(max(0.05, 1 - min(0.95, d.x ** 2 + d.y ** 2)))
    for _ in range(24):
        p = head(d) - HC
        d.x += (x - p.x) / RX * 0.8
        d.y += (y - p.y) / RU * 0.8
        d.z = math.sqrt(max(0.02, 1 - min(0.98, d.x ** 2 + d.y ** 2)))
    e = 0.004
    n = (head(d + V((e, 0, 0))) - head(d - V((e, 0, 0)))).cross(head(d + V((0, e, 0))) - head(d - V((0, e, 0)))).normalized()
    if n.z < 0:
        n = -n
    return head(d) + n * off, n


def way(phi, theta):
    """A direction: phi round her head from the front (degrees, + to x), theta down from the top."""
    a, b = math.radians(phi), math.radians(theta)
    return V((math.sin(a) * math.sin(b), math.cos(b), math.cos(a) * math.sin(b)))


def decal(p, outline, at, stuff, lift=0.0010, dome=0.0016, paint=None):
    """A shape lying on her face: outline [(x, y) ...] round its middle `at` (from the head's middle)."""
    rows = []
    for r, up in ((1.0, -0.003), (0.97, lift), (0.60, lift + dome * 0.8), (0.0, lift + dome)):
        rows.append([tuple(on_face(at[0] + x * r, at[1] + y * r, up)[0]) for x, y in (outline if r else [(0, 0)])])
    p.rows(rows, stuff, tag="Head", cap0=False, cap1=False, paint=paint, out=lambda c: c - U(HC))


def line(p, pts, width, stuff, lift=0.0020, flat=0.45, n=10):
    """A round line drawn on her face."""
    P = along(catmull([V((x, y, 0)) for x, y in pts], 6), n)
    q = [on_face(a.x, a.y, lift) for a in P]
    w = [width(i / n) if callable(width) else width for i in range(n + 1)]
    blade(p, [a for a, _ in q], [b for _, b in q], w, [v * flat for v in w], stuff, 6, "Head")


# ------------------------------------------------------------------------------------------------ where her limbs are, as made

SHOULDER, ELBOW, WRIST = V((0.104, 1.146, -0.006)), V((0.252, 1.030, 0.000)), V((0.392, 0.918, 0.022))
HIP, KNEE, ANKLE, TOE = V((0.050, 0.850, -0.004)), V((0.053, 0.480, 0.006)), V((0.054, 0.140, -0.010)), V((0.058, 0.056, 0.062))


def on(s, q):
    return V((q.x * s, q.y, q.z))


def side(s):
    return ".L" if s < 0 else ".R"


# (the shoulders' and the hips' own height, half their width, half their depth, how far ahead)
TORSO = [(0.775, 0.060, 0.060, -0.004), (0.800, 0.094, 0.076, -0.004), (0.850, 0.103, 0.082, -0.006), (0.905, 0.091, 0.073, -0.004), (0.965, 0.070, 0.057, 0.0), (1.010, 0.068, 0.057, 0.002), (1.055, 0.078, 0.066, 0.004),
         (1.095, 0.089, 0.075, 0.006), (1.130, 0.099, 0.070, 0.002), (1.158, 0.106, 0.057, -0.004), (1.182, 0.088, 0.045, -0.008), (1.200, 0.045, 0.038, -0.010)]


def torso(y, more=0.0):
    at = lambda k: straight([(r[0], r[k]) for r in TORSO], y)
    return at(1) + more, at(2) + more, at(3)


# ------------------------------------------------------------------------------------------------ her parts

def skin_paint(q, n, i, j):
    """Warmer at the cheeks and the nose, darker under the chin and the fringe."""
    r, k = q - HC, 0.0
    if q.y > 1.25 and r.z > 0.02:
        for s in (-1, 1):
            k += 0.62 * math.exp(-((r.x - s * 0.074) / 0.026) ** 2 - ((r.y + 0.064) / 0.017) ** 2)
        k += 0.28 * math.exp(-(r.x / 0.014) ** 2 - ((r.y + 0.050) / 0.012) ** 2)
    neck = ease((1.262 - q.y) / 0.020) * ease((q.y - 1.195) / 0.03) * (abs(q.x) < 0.06)
    brow = ease((r.y - 0.045) / 0.05) * 0.35 * (r.length < 0.2)
    return mix(mix(SKIN, WARM, k), SHADE, 0.55 * neck + brow)


SK = vk.over("Zana Skin", skin_paint)


def body():
    p = Cage("Skin")
    n, rows = 28, []
    for v in range(19):
        s = math.cos(math.pi * v / 18)
        h = math.sqrt(max(0.0, 1 - s * s))
        rows.append([tuple(head((math.sin(TAU * j / n) * h, s, math.cos(TAU * j / n) * h))) for j in range(n if 0 < v < 18 else 1)])
    p.rows(rows, "Zana Skin", tag="Head", paint=SK)
    q, nn = on_face(0, -0.050, 0.0)
    p.egg(tuple(q + nn * 0.0015), (0.0090, 0.0082, 0.0098), "Zana Skin", around=8, along=6, tag="Head", paint=SK)
    p.tube([(0, 1.175, -0.010), (0, 1.205, -0.010), (0, 1.235, -0.006), (0, 1.270, 0.000)], [0.036, 0.0300, 0.0290, 0.036], "Zana Skin", 12, tag="Neck", paint=SK)
    p.rows(ringed([r for r in TORSO if r[0] > 1.05], 18), "Zana Skin", tag="Trunk", paint=SK)
    for s in (-1, 1):
        P = limb(p, [V((s * 0.072, 1.160, -0.006)), on(s, SHOULDER), on(s, SHOULDER.lerp(ELBOW, 0.5)), on(s, ELBOW), on(s, ELBOW.lerp(WRIST, 0.5)), on(s, WRIST)],
                 [(0, 0.020), (0.12, 0.0315), (0.25, 0.0300), (0.45, 0.0245), (0.58, 0.0240), (0.72, 0.0230), (1, 0.0150)], "Zana Skin", SK, 10, 3, "Arm" + side(s))
        hand(p, on(s, WRIST), P[-1] - P[-3], (s * -0.10, 0.10, 1.0), "Zana Skin", SK, "Hand" + side(s), 1.06)
        limb(p, [on(s, HIP) + V((0, 0.02, 0)), on(s, HIP.lerp(KNEE, 0.35)), on(s, HIP.lerp(KNEE, 0.7)), on(s, KNEE), on(s, KNEE.lerp(ANKLE, 0.35))], [(0, 0.052), (0.25, 0.054), (0.55, 0.043), (0.80, 0.0350), (1, 0.0345)], "Zana Skin", SK, 10, 3, "Leg" + side(s))
    return p.finish(1)


# ---- hair

def strand(shift=0.0, tip=1.0):
    """The colours of a lock, from its root to its tip; darker in its grooves, a soft light across it near the root."""
    root, mid, end, light = HAIR

    def rule(q, n, t, groove):
        c = vk.ramp([(0, root), (0.42, mid), (1.0, end)], t * tip + shift)
        c = mix(c, root, 0.42 * groove * (1 - 0.45 * t))
        return mix(c, light, 0.55 * math.exp(-((t - 0.20) / 0.08) ** 2) * (1 - groove) + 0.16 * ease(n.y))
    return rule


HAIRLINE = [(0, 42), (30, 48), (58, 66), (80, 84), (110, 108), (180, 122)]
KNOT = head(way(180, 26), 0.030)                             # where the ponytail is tied
# the ponytail's way: up, back, down, and round to her left: it hangs so by itself, the game's bones move it from there
TAIL = [KNOT, KNOT + V((-0.012, 0.056, -0.030)), KNOT + V((-0.055, 0.074, -0.066)), KNOT + V((-0.130, 0.022, -0.074)), KNOT + V((-0.186, -0.120, -0.040)), KNOT + V((-0.196, -0.285, -0.014)), KNOT + V((-0.212, -0.445, -0.004)),
        KNOT + V((-0.280, -0.580, 0.000)), KNOT + V((-0.385, -0.655, 0.000)), KNOT + V((-0.490, -0.655, 0.000)), KNOT + V((-0.565, -0.605, 0.000))]


def lock_way(s, h=0):
    """The long locks before her shoulders."""
    P = [head(way(s * (62 + 8 * h), 44), 0.002), head(way(s * (84 + 4 * h), 86), 0.026)]
    y0 = P[-1].y
    for j in range(1, 8):
        t = j / 7
        w = 0.024 * math.sin(t * 8.6 + 1.4 * h) * ease(t / 0.35) * s
        P.append(V((s * (0.142 + 0.018 * h - 0.022 * ease(t / 0.4)) + w, y0 - 0.41 * (1 - 0.20 * h) * t, 0.026 + 0.076 * ease(t / 0.45) + 0.014 * h + 0.010 * math.cos(t * 8.6 + 1.4 * h))))
    return P


def hair():
    p = Cage("Hair")
    root, mid, _, light = HAIR
    n, m, rows = 44, 10, []
    grooves = 11
    groove = lambda phi: 0.5 - 0.5 * math.cos(math.radians(phi) * grooves * 2 + 1.5 * math.sin(math.radians(phi) * 3))
    for i in range(m + 2):
        t = min(1.0, i / (m - 1))
        row = []
        for j in range(n if i else 1):
            phi = 360 * j / n
            end = curve(HAIRLINE, abs((phi + 180) % 360 - 180))
            d = way(phi, max(0.4, t * end))
            r = lerp(0.021, 0.016, t) + 0.004 * ease((-d.z - 0.05) / 0.6) - 0.0036 * groove(phi) * ease((t - 0.06) / 0.25)
            r -= 0.008 * math.exp(-(d.x / 0.05) ** 2) * ease(t / 0.1) * ease((d.z + 0.1) / 0.4)
            if i == m:
                r, d = 0.003, way(phi, end + 0.8)
            if i == m + 1:
                r, d = -0.012, way(phi, end - 3)
            row.append(tuple(head(d, r)))
        rows.append(row)

    def rule(q, nn, i, j):
        r = q - HC
        g = groove(360 * j / n)
        c = mix(mix(root, mid, 0.35 + 0.45 * ease((r.y + 0.02) / 0.15)), root, 0.45 * g)
        return mix(c, light, 0.60 * math.exp(-((r.y - 0.092) / 0.020) ** 2) * (1 - g) * ease((r.z + 0.09) / 0.08))
    p.rows(rows, "Zana Hair", tag="Head", paint=vk.over("Zana Hair", rule), cap0=False, cap1=False, out=lambda c: c - U(HC))
    outward = lambda i, q: (q - HC) if q.y > 1.22 else V((q.x * 0.6, 0.0, q.z + 0.02))
    # a swept fringe
    FR = [(0, 0.40), (0.25, 0.95), (0.60, 1.0), (0.85, 0.55), (1, 0.03)]
    P0 = -14
    for i, (pts, w) in enumerate((([(P0, 10), (P0 - 26, 30, 0.004), (P0 - 52, 48, 0.008), (P0 - 74, 66, 0.010), (P0 - 88, 88, 0.008), (P0 - 92, 108, 0.004)], 0.034),
                                  ([(P0, 10), (P0 - 18, 28, 0.004), (P0 - 38, 44, 0.010), (P0 - 58, 58, 0.013), (P0 - 72, 74, 0.012), (P0 - 76, 90, 0.008)], 0.030),
                                  ([(P0, 10), (P0 - 10, 26, 0.004), (P0 - 24, 42, 0.011), (P0 - 40, 55, 0.014), (P0 - 52, 68, 0.013), (P0 - 56, 79, 0.010)], 0.026),
                                  ([(P0 + 2, 10), (P0 - 2, 26, 0.004), (P0 - 10, 41, 0.010), (P0 - 21, 53, 0.013), (P0 - 31, 63, 0.012), (P0 - 36, 71, 0.009)], 0.020),
                                  ([(P0 + 2, 10), (P0 + 12, 28, 0.004), (P0 + 26, 46, 0.009), (P0 + 42, 64, 0.011), (P0 + 56, 84, 0.009), (P0 + 60, 104, 0.004)], 0.032),
                                  ([(P0 + 2, 10), (P0 + 7, 28, 0.004), (P0 + 15, 44, 0.010), (P0 + 28, 58, 0.013), (P0 + 39, 74, 0.012), (P0 + 41, 87, 0.009)], 0.023))):
        lock(p, [head(way(a, b), 0.019 + (c[0] if c else 0.0)) for a, b, *c in pts], outward, w, 0.0105, "Zana Hair", strand(0.05 * (i % 2)), FR, "Head", 2, 8)
    for s in (-1, 1):
        for h, wide in ((0, 0.034), (1, 0.024)):
            lock(p, lock_way(s, h), lambda t, q: V((q.x * 1.6, 0, 0.6)), wide, wide * 0.66, "Zana Hair", strand(0.04 * h), [(0, 0.45), (0.2, 0.95), (0.6, 1.0), (0.85, 0.55), (1, 0.03)], "Lock" + side(s), 2, 8)
    # the ponytail: locks round one way, thick in its middle, parting toward the tips
    W = [(0, 0.40), (0.10, 0.80), (0.35, 1.05), (0.68, 0.95), (0.88, 0.50), (1, 0.02)]
    F = frames(TAIL, V((0.25, 0.10, 1.0)))
    for i in range(9):
        a = TAU * i / 8
        k = 0 if i == 8 else 1
        spread = [(0, 0.55), (0.12, 1.0), (0.5, 1.45), (0.8, 1.75), (1, 2.3)]
        N = len(TAIL)
        uneven = [0.0, 0.04, -0.03, 0.05, -0.05, 0.02, 0.05, -0.03, 0.06][i]
        pts = []
        for j, (c, u, v) in enumerate(F):
            t = j / (N - 1)
            r = 0.031 * curve(spread, t) * k
            q = c + u * math.cos(a) * r * 1.25 + v * math.sin(a) * r * 0.85
            pts.append(q + (F[min(j + 1, N - 1)][0] - F[max(j - 1, 0)][0]) * uneven * t)
        lock(p, pts, lambda t, q, a=a: V((math.cos(a) * 0.5 + 0.2, 0.15, math.sin(a) + 0.5)), 0.050, 0.033, "Zana Hair", strand(0.03 * math.sin(i * 2.1)), W, "Tail", 2, 8)
    return p.finish(1)


# ---- her dress

BLUE, DEEP, ICE = "#3F7BF2", "#2C46C8", "#9FD4FF"


def dress():
    p = Cage("Dress")
    D = "Zana Dress"
    neck = lambda g: 1.124 + 0.045 * math.cos(g) * (0.6 + 0.4 * (math.sin(g) > 0))                  # one shoulder higher than the other
    n, rows = 24, []
    for i in range(10):
        t = i / 9
        row = []
        for j in range(n):
            g = TAU * j / n
            y = lerp(0.840, neck(g), t)
            w, d, o = torso(y, 0.0065)
            row.append((math.cos(g) * w, y, math.sin(g) * (d if math.sin(g) >= 0 else d * 0.92) + o))
        rows.append(row)
    edge = [rows[9][j % n] for j in range(n + 1)]
    rows.append([(x * 0.955, y - 0.004, z * 0.955) for x, y, z in rows[-1]])
    p.rows(rows, D, tag="Trunk", cap0=False, cap1=False, paint=vk.over(D, lambda q, nn, i, j: mix(mix(DEEP, BLUE, ease((q.y - 0.90) / 0.20)), ICE, 0.45 * ease((nn.y - 0.2) / 0.6) + 0.25 * math.exp(-((abs(q.x) - 0.045) / 0.014) ** 2))), out=lambda m: V((m.x, m.y, 0)))
    p.tube(edge, 0.0044, "Zana Gold", 6, caps=False, tag="Trunk")
    w, d, o = torso(0.955, 0.012)
    p.tube([(math.cos(TAU * j / 20) * w, 0.955 - 0.010 * math.sin(TAU * j / 20), math.sin(TAU * j / 20) * d + o) for j in range(21)], 0.0088, "Zana Gold", 6, caps=False, tag="Belt")
    # three points on her higher shoulder
    for j, (a, L) in enumerate(((0, 0.095), (42, 0.105), (90, 0.085))):
        d = V((math.cos(math.radians(a)) * 0.95, -0.12 - 0.25 * (j == 2), math.sin(math.radians(a)) * 0.6 - 0.2)).normalized()
        q = V((0.092, 1.160, -0.004 + 0.012 * j))
        petal(p, [q - d * 0.02, q + d * L * 0.35 + UP * 0.012, q + d * L * 0.75 + UP * 0.012, q + d * L], V((0.4, 0.9, 0.3)), 0.028, SHARP, D, two(BLUE, "#CFE8FF"), "Points", cup=0.4, steps=2)
    # the skirt: white petals under two rounds of blue points, longer behind
    for cnt, long, flare, lift, wide, wd, cols, turn in ((12, 0.225, 0.190, 0.090, 0.058, ROUND, two("#BFD8FF", "#F3F8FF", "#FFFFFF"), 0.0), (9, 0.300, 0.165, 0.085, 0.072, SHARP, two(DEEP, "#69B4FF", "#D8EEFF", "#8FC4FF"), 0.0),
                                                         (9, 0.170, 0.120, 0.045, 0.056, SHARP, two("#2338B4", "#4A86F5", "#BFE0FF", "#8FC4FF"), 0.5)):
        for i in range(cnt):
            a = TAU * (i + turn) / cnt
            rear = 0.5 - 0.5 * math.sin(a)
            L = long * (1 + 0.75 * rear ** 2)
            o = V((math.cos(a), 0, math.sin(a)))
            pts = []
            for j in range(5):
                t = j / 4
                r = 0.074 + 0.030 * ease(t / 0.35) + flare * t ** 1.15 * (1 + 0.25 * rear)
                pts.append(V((o.x * r, 0.945 - L * t + lift * t ** 2.6, o.z * r * 0.94)))
            petal(p, pts, lambda t, q, o=o: o + V((0, 0.35, 0)), wide * (1 + 0.15 * rear), wd, D, cols, "Skirt", cup=0.30, thick=0.0036, steps=2)
    for s in (-1, 1):                                          # two long ribbons from her belt
        petal(p, ribbon_way(s), V((0, 0.2, -1)), 0.030, [(0, 0.3), (0.5, 0.8), (0.9, 1.0), (1, 0.1)], D, two("#5D9BFF", "#FFB9E4"), "Ribbon" + side(s), cup=0.2, steps=2, half=1)
    F = V((0, 0.1, 1))
    jewel(p, (0, 0.948, 0.080), F, star(0.034), "Zana Gold", 0.010, tag="Belt")
    jewel(p, (0.070, 1.145, 0.062), (0.4, 0.2, 1), star(0.021), "Zana Gold", 0.008, tag="Trunk")
    # the star that ties her hair, and a thin band
    e = (TAIL[1] - TAIL[0]).normalized()
    a, b = e.cross(V((0, 0, 1))).normalized(), None
    b = e.cross(a)
    p.tube([tuple(KNOT + e * 0.012 + (a * math.cos(TAU * j / 14) + b * math.sin(TAU * j / 14)) * 0.036) for j in range(15)], 0.0100, "Zana Gold", 6, caps=False, tag="Head")
    jewel(p, KNOT + V((0, 0.020, 0.054)), (0, 0.25, 1), star(0.043), "Zana Gold", 0.012, tag="Head")
    # points at her wrists
    for s in (-1, 1):
        q, d = on(s, ELBOW.lerp(WRIST, 0.40)), (on(s, WRIST) - on(s, ELBOW)).normalized()
        e1 = d.cross(V((0.2, 0.3, 1))).normalized()
        e2 = d.cross(e1)
        p.tube([tuple(q + (e1 * math.cos(TAU * j / 12) + e2 * math.sin(TAU * j / 12)) * 0.0265) for j in range(13)], 0.0048, "Zana Gold", 6, caps=False, tag="Arm" + side(s))
        for j in range(5):
            o = e1 * math.cos(TAU * j / 5) + e2 * math.sin(TAU * j / 5)
            petal(p, [q + o * 0.022, q + o * 0.038 + d * 0.040, q + o * 0.072 + d * 0.085], lambda t, x, o=o: o, 0.023, SHARP, D, two(BLUE, "#D6ECFF"), "Arm" + side(s), cup=0.25, thick=0.003, steps=2, half=1)
    return p.finish(1)


def ribbon_way(s):
    return [V((s * 0.040, 0.950, -0.070)), V((s * 0.075, 0.860, -0.120)), V((s * 0.100 - 0.02, 0.720, -0.150)), V((s * 0.095 - 0.06, 0.570, -0.150)), V((s * 0.115 - 0.11, 0.440, -0.140)), V((s * 0.100 - 0.18, 0.350, -0.130))]


def boots():
    p = Cage("Boots")
    B, a, b, c = "Zana Boot", "#EAF2FF", "#7FB4FF", "#FFFFFF"
    for s in (-1, 1):
        L = side(s)
        K, A, T = on(s, KNEE), on(s, ANKLE), on(s, TOE)
        top = K.lerp(A, 0.10)
        Q = along([top, K.lerp(A, 0.45), A + V((0, 0.004, 0))], 6)
        p.tube([tuple(q) for q in Q], [curve([(0, 0.0420), (0.35, 0.0425), (0.75, 0.0320), (1, 0.0290)], i / 6) for i in range(7)], B, 10, tag="Shin" + L, paint=vk.over(B, lambda q, nn, i, j: mix(mix(b, a, ease(i / 5)), c, 0.35 * ease((nn.y - 0.1) / 0.8))))
        f = (T - A).normalized()
        up = (UP - f * UP.dot(f)).normalized()
        sd = f.cross(up)
        rows = []
        for t, w, h, dy in ((-0.24, 0.020, 0.022, 0.0), (-0.10, 0.0280, 0.030, 0.0), (0.15, 0.0290, 0.031, 0.0), (0.45, 0.0280, 0.0235, -0.004), (0.80, 0.0270, 0.0175, -0.008), (1.02, 0.0110, 0.0090, -0.011)):
            q = A + (T - A) * t + up * dy
            rows.append([tuple(q + sd * math.cos(TAU * j / 10) * w + up * math.sin(TAU * j / 10) * h) for j in range(10)])
        p.rows(rows, B, tag="Foot" + L, paint=vk.over(B, lambda q, nn, i, j: mix(a, c, 0.35 * ease((nn.y - 0.1) / 0.8))))
        h0 = A - f * 0.012 - up * 0.020
        p.tube([tuple(h0), tuple(h0 - up * 0.042)], [0.0130, 0.0085], "Zana Gold", 8, tag="Foot" + L)
        d = (A - K).normalized()
        e1 = d.cross(V((0, 0, 1))).normalized()
        e2 = d.cross(e1)
        # the turned-over cuff: one piece, its edge in points
        ring = lambda r, up, tip=0.0: [tuple(top + (e1 * math.cos(TAU * j / 12) + e2 * math.sin(TAU * j / 12)) * (r + tip * 0.35 * (j % 2 == 0)) - d * (up + tip * (j % 2 == 0))) for j in range(12)]
        p.rows([ring(0.0400, -0.016), ring(0.0500, -0.010), ring(0.0545, 0.012), ring(0.0590, 0.020, 0.030), ring(0.0510, 0.018, 0.028), ring(0.0400, 0.000)], B, tag="Shin" + L, cap0=False, cap1=False, paint=vk.over(B, lambda q, nn, i, j: mix("#CFE2FF", c, 0.3 + 0.35 * i)))
    return p.finish(1)


# ---- her wings: panes with a picture (tools/zana/wings.py draws it by the same numbers: round the edge, and from the root to the edge)

WINGS = {
    "Wing": dict(edge=[(0.03, 0.0), (0.14, 0.34), (0.30, 0.62), (0.56, 0.86), (0.66, 0.80), (0.62, 0.56), (0.74, 0.44), (0.62, 0.24), (0.38, 0.06)], root=(0.03, 0.0), veins=[0.09, 0.18, 0.27, 0.35, 0.44, 0.53, 0.62, 0.72, 0.84],
                 colours=("#F4FBFF", "#7FC8FF", "#4B5CF0", "#FFFFFF", "#FFFFFF"), back=0.0, swing=1.0, part=(0.5, 1.0)),
    "Winglet": dict(edge=[(0.03, -0.02), (0.34, 0.02), (0.60, -0.06), (0.54, -0.22), (0.50, -0.46), (0.36, -0.60), (0.26, -0.40), (0.14, -0.20)], root=(0.03, -0.02), veins=[0.10, 0.20, 0.30, 0.40, 0.50, 0.60, 0.72, 0.86],
                    colours=("#F4FBFF", "#C6A0FF", "#7A50E6", "#FFFFFF", "#FFFFFF"), back=-0.012, swing=0.8, part=(0.0, 0.5)),
}
WING_AT = 1.085                                               # the height of their roots


def wing_edge(name, n):
    """Its outline at n + 1 even places, from the root round."""
    E = [V((x, y, 0)) for x, y in WINGS[name]["edge"]]
    m, out = len(E), []
    for i in range(m):
        a, b, c, d = E[(i - 1) % m], E[i], E[(i + 1) % m], E[(i + 2) % m]
        out += [0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for t in (j / 20 for j in range(20))]
    return along(out + [out[0]], n)


def wings(picture=None):
    out, nu, nv = [], 72, 5
    for name, w in WINGS.items():
        E, R = wing_edge(name, nu), V((*w["root"], 0))
        for s in (-1, 1):
            verts, uv = [], []
            for i in range(nu + 1):
                for k in range(nv + 1):
                    v = (k / nv) ** 0.85
                    q = R.lerp(E[i], v)
                    far = (q - R).length
                    z = -0.055 - 0.20 * far * far * w["swing"] - 0.30 * far * w["swing"] + w["back"] + 0.010 * math.sin(v * 9 + i / nu * 20) * v
                    verts.append(tuple(U((q.x * s, q.y + WING_AT, z))))
                    uv.append((i / nu, lerp(w["part"][0] + 0.004, w["part"][1] - 0.004, v)))
            faces = [(a, a + 1, a + nv + 2, a + nv + 1) for i in range(nu) for a in (i * (nv + 1) + k for k in range(nv))]
            me = bpy.data.meshes.new(name + side(s))
            me.from_pydata(verts, [], faces)
            me.polygons.foreach_set("use_smooth", [True] * len(faces))
            u = me.uv_layers.new(name="Picture")
            for f in me.polygons:
                for li in f.loop_indices:
                    u.data[li].uv = uv[me.loops[li].vertex_index]
            me.materials.append(wing_stuff(picture))
            o = bpy.data.objects.new(name + side(s), me)
            bpy.context.scene.collection.objects.link(o)
            out.append(o)
    return out


def wing_stuff(picture=None):
    m = bpy.data.materials.get("Zana Wing")
    if m:
        return m
    picture = picture or os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Fairy", "Art", "zana_wings.png")
    m = bpy.data.materials.new("Zana Wing")
    m.use_nodes = True
    t = m.node_tree
    n = next(q for q in t.nodes if q.type == "BSDF_PRINCIPLED")
    a = t.nodes.new("ShaderNodeTexImage")
    a.image = bpy.data.images.load(os.path.abspath(picture))
    a.extension = "EXTEND"
    t.links.new(a.outputs[0], n.inputs["Base Color"])
    t.links.new(a.outputs[0], n.inputs["Emission Color"])
    t.links.new(a.outputs[1], n.inputs["Alpha"])
    n.inputs["Emission Strength"].default_value = 0.26
    n.inputs["Roughness"].default_value = 0.30
    n.inputs["Coat Weight"].default_value = 0.3
    return m


# ---- her face: an object for every look, the game shows one of each

EX, EY, EW, EH, TILT = 0.0525, -0.014, 0.0340, 0.0335, 0.17


def lid(x):
    return EH * (max(0.0, 1 - abs(x) ** 2.5)) ** 0.60


def low(x):
    return -EH * 0.84 * (max(0.0, 1 - abs(x) ** 2.4)) ** 0.62


def faces():
    out = []
    p = Cage("eyes open")
    for s in (-1, 1):
        at = (s * EX, EY)
        pt = lambda x, y: (s * x * EW, y + TILT * x * EW)
        A = lambda x, y: (at[0] + pt(x, y)[0], at[1] + pt(x, y)[1])
        c = lambda i, n: math.cos(math.pi * i / n)
        up, dn = [pt(c(i, 12), lid(c(i, 12))) for i in range(13)], [pt(-c(i, 12), low(-c(i, 12))) for i in range(1, 12)]
        shade = [pt(1.13 * c(i, 10), lid(0.98 * c(i, 10)) + 0.0085 * math.sin(math.pi * i / 10) ** 0.7 + 0.005 * max(0, c(i, 10))) for i in range(11)]
        decal(p, shade + [pt(-1.0 + 2 * i / 6, 0.002) for i in range(1, 6)], at, "Zana Shadow", 0.0003, 0.0004)
        decal(p, up + dn, at, "Zana White", 0.0009, 0.0010)
        cx, iy, iw, ih = -0.09 * EW, 0.0015, 0.0258, 0.0345
        clip = lambda x, y: (x, max(low(min(1, abs(x / EW))) * 0.97, min(lid(min(1.0, abs(x / EW))) * 0.98, y)))
        ring = lambda a, b, dy=0.0, k=22: [(s * q[0], q[1] + TILT * q[0]) for q in (clip(cx + math.cos(TAU * i / k) * a, iy + dy + math.sin(TAU * i / k) * b) for i in range(k))]
        decal(p, ring(iw, ih), at, "Zana Rim", 0.0020, 0.0008)
        decal(p, ring(iw * 0.90, ih * 0.90), at, "Zana Iris", 0.0030, 0.0008, paint=vk.over("Zana Iris", lambda q, n, i, j: vk.ramp([(0, "#B9C6FF"), (0.45, "#6C63E8"), (1, "#3B2A9E")], (q.y - HC.y - EY + 0.030) / 0.052)))
        decal(p, ring(iw * 0.50, ih * 0.52, 0.001, 16), at, "Zana Pupil", 0.0040, 0.0005)
        decal(p, oval(0.0066, 0.0080, 12), (at[0] + s * cx - 0.0088, at[1] + 0.0125), "Zana Glint", 0.0050, 0.0006)
        decal(p, oval(0.0037, 0.0041, 8), (at[0] + s * cx + 0.0095, at[1] - 0.0130), "Zana Glint", 0.0050, 0.0005)
        line(p, [A(-1.02, -0.003), A(-0.80, lid(0.80)), A(-0.30, lid(0.30)), A(0.30, lid(0.30)), A(0.80, lid(0.80)), A(1.06, 0.0050), A(1.33, 0.0165)], lambda t: 0.0018 + 0.0048 * ease(t / 0.75) * (1 - 0.94 * ease((t - 0.80) / 0.20)), "Zana Line", 0.0036, n=14)
        line(p, [A(0.84, 0.0190), A(1.06, 0.0245), A(1.20, 0.0335)], lambda t: 0.0028 * (1 - 0.9 * t), "Zana Line", 0.0036, n=4)
        line(p, [A(0.15, low(0.15) - 0.0004), A(0.62, low(0.62) - 0.0004), A(1.0, -0.001)], lambda t: 0.0005 + 0.0014 * t, "Zana Line", 0.0024, n=6)
    out.append(p.finish(1))
    lash = lambda t: 0.0020 + 0.0038 * math.sin(math.pi * min(1, 0.12 + 0.80 * t))
    for name, shape in (("eyes shut", ((-1.0, 0.000), (-0.55, -0.0135), (0.0, -0.0190), (0.55, -0.0125), (1.0, 0.0010), (1.28, 0.0050))), ("eyes happy", ((-1.02, -0.0150), (-0.62, 0.0050), (0.0, 0.0140), (0.62, 0.0070), (1.02, -0.0110), (1.25, -0.0130)))):
        p = Cage(name)
        for s in (-1, 1):
            q = [(s * (EX + x * EW), EY + y + TILT * x * EW * 0.6) for x, y in shape]
            line(p, q, lash, "Zana Line", 0.0030, n=12)
            for x, y, dx, dy in ((0.78, -0.004, 0.32, -0.010), (1.02, 0.002, 0.34, -0.004)) if name == "eyes shut" else ((0.80, 0.0015, 0.36, 0.010), (1.02, -0.008, 0.36, 0.006)):
                a = (s * (EX + x * EW), EY + y + TILT * x * EW * 0.6)
                line(p, [a, (a[0] + s * dx * EW * 0.5, a[1] + dy * 0.6), (a[0] + s * dx * EW, a[1] + dy)], lambda t: 0.0026 * (1 - 0.85 * t), "Zana Line", 0.0030, n=3)
        out.append(p.finish(1))
    # brows: calm, brave (down toward the nose), worried (up toward it)
    for name, a, b in (("brows calm", 0.0, 0.0), ("brows brave", -0.0125, 0.0055), ("brows worried", 0.0105, -0.0075)):
        p = Cage(name)
        for s in (-1, 1):
            line(p, [(s * 0.024, 0.0405 + a), (s * 0.046, 0.0500 + a * 0.5), (s * 0.072, 0.0515 + b * 0.5), (s * 0.096, 0.0415 + b)], lambda t: 0.0048 * (0.50 + 0.5 * math.sin(math.pi * min(1, t * 0.8 + 0.25))) * (1 - 0.75 * ease((t - 0.6) / 0.4)), "Zana Brow", 0.0016, n=8)
        out.append(p.finish(1))
    # mouths
    my = -0.0800

    def open_(p, mw, sag, deep, y=my):
        """A laughing mouth: its corners up, teeth above, a tongue."""
        top = lambda x: sag * x * x + 0.0012 * math.cos(x * math.pi * 2) * (1 - abs(x))
        bot = lambda x: sag - deep * (1 - x * x) ** 0.80
        c = [math.cos(math.pi * i / 10) for i in range(11)]
        decal(p, [(x * mw, top(x)) for x in c] + [(-x * mw, bot(-x)) for x in c[1:-1]], (0, y), "Zana Mouth", 0.0010, 0.0004)
        decal(p, [(x * mw * 0.90, top(x) - 0.0006) for x in c] + [(-x * mw * 0.90, max(-deep * 0.30 * (1 - x ** 6), bot(-x) + 0.0004)) for x in c[1:-1]], (0, y), "Zana Teeth", 0.0020, 0.0004)
        decal(p, oval(mw * 0.40, deep * 0.18, 12), (0, y + sag - deep * 0.80), "Zana Tongue", 0.0020, 0.0004)
        line(p, [(-mw * 1.06, y + sag + 0.0010), (-mw * 0.5, y + top(0.5) + 0.0010), (-0.004, y + 0.0026), (0, y + 0.0016), (0.004, y + 0.0026), (mw * 0.5, y + top(0.5) + 0.0010), (mw * 1.06, y + sag + 0.0010)], lambda t: 0.0008 + 0.0017 * math.sin(math.pi * t), "Zana Lips", 0.0024, n=12)
        line(p, [(-mw * 0.98, y + sag - 0.0010), (-mw * 0.6, y + bot(0.6) - 0.0004), (0, y + bot(0) - 0.0006), (mw * 0.6, y + bot(0.6) - 0.0004), (mw * 0.98, y + sag - 0.0010)], lambda t: 0.0006 + 0.0025 * math.sin(math.pi * t) ** 1.2, "Zana Lips", 0.0024, n=10)
    p = Cage("mouth smile")
    open_(p, 0.0260, 0.0040, 0.0165)
    out.append(p.finish(1))
    p = Cage("mouth grin")
    open_(p, 0.0320, 0.0062, 0.0285)
    out.append(p.finish(1))
    p = Cage("mouth oh")
    decal(p, oval(0.0120, 0.0145, 14), (0, my - 0.004), "Zana Lips", 0.0008, 0.0004)
    decal(p, oval(0.0090, 0.0115, 14), (0, my - 0.004), "Zana Mouth", 0.0018, 0.0004)
    decal(p, oval(0.0058, 0.0036, 8), (0, my - 0.0112), "Zana Tongue", 0.0026, 0.0004)
    out.append(p.finish(1))
    p = Cage("mouth brave")                                    # a one-sided smile
    line(p, [(-0.0230, -0.0815), (-0.0100, -0.0850), (0.0060, -0.0835), (0.0200, -0.0755), (0.0265, -0.0690)], lambda t: 0.0010 + 0.0026 * math.sin(math.pi * t), "Zana Lips", 0.0024, n=10)
    line(p, [(-0.0220, -0.0808), (-0.0100, -0.0840), (0.0060, -0.0824), (0.0200, -0.0745), (0.0262, -0.0684)], lambda t: 0.0010, "Zana Mouth", 0.0036, n=8)
    out.append(p.finish(1))
    return out


def build(picture=None):
    return [body(), hair(), dress(), boots()] + wings(picture) + faces()


# ---------------------------------------------------------------------------------------------------- the skeleton

def cut(P, at):
    """Places along a line of points, at these shares of its length."""
    Q = along(catmull(P, 6), 60)
    return [Q[int(round(60 * t))] for t in at]


TAILS = cut(TAIL, (0, 0.22, 0.46, 0.72, 1.0))


def bones():
    """bone: where it turns, where it points, whose child it is."""
    B = {
        "Root": ((0, 0.80, 0), (0, 0.86, 0), None), "Hips": ((0, 0.870, -0.004), (0, 0.940, -0.004), "Root"), "Spine": ((0, 0.950, -0.002), (0, 1.140, -0.004), "Hips"), "Neck": ((0, 1.190, -0.010), (0, 1.250, -0.004), "Spine"),
        "Head": ((0, 1.250, -0.004), (0, 1.520, 0.010), "Neck"),
        "Skirt.F": ((0, 0.935, 0.070), (0, 0.740, 0.200), "Hips"), "Skirt.B": ((0, 0.935, -0.075), (0, 0.700, -0.230), "Hips"), "Skirt.L": ((-0.085, 0.935, 0), (-0.230, 0.740, 0), "Hips"), "Skirt.R": ((0.085, 0.935, 0), (0.230, 0.740, 0), "Hips"),
    }
    for k, (a, b) in enumerate(zip(TAILS, TAILS[1:])):
        B["Tail" + "ABCD"[k]] = (tuple(a), tuple(b), "Tail" + "ABCD"[k - 1] if k else "Head")
    for s in (-1, 1):
        L = side(s)
        S, E, W, H, K, A, T = (on(s, q) for q in (SHOULDER, ELBOW, WRIST, HIP, KNEE, ANKLE, TOE))
        a, b, c = cut(lock_way(s), (0.28, 0.62, 1.0))
        r = cut(ribbon_way(s), (0, 0.5, 1.0))
        B.update({
            "Arm" + L: (tuple(S), tuple(E), "Spine"), "Fore" + L: (tuple(E), tuple(W), "Arm" + L), "Hand" + L: (tuple(W), tuple(W + (W - E).normalized() * 0.09), "Fore" + L),
            "Leg" + L: (tuple(H), tuple(K), "Hips"), "Shin" + L: (tuple(K), tuple(A), "Leg" + L), "Foot" + L: (tuple(A), tuple(T), "Shin" + L),
            "Wing" + L: ((s * 0.030, WING_AT, -0.055), (s * 0.45, WING_AT + 0.50, -0.27), "Spine"), "Winglet" + L: ((s * 0.030, WING_AT - 0.02, -0.067), (s * 0.45, WING_AT - 0.24, -0.20), "Spine"),
            "LockA" + L: (tuple(a), tuple(b), "Head"), "LockB" + L: (tuple(b), tuple(c), "LockA" + L), "RibbonA" + L: (tuple(r[0]), tuple(r[1]), "Hips"), "RibbonB" + L: (tuple(r[1]), tuple(r[2]), "RibbonA" + L),
        })
    return B


def share(P, q):
    """How far along a line of points a place lies, 0 .. 1."""
    best, at = 9e9, 0.0
    for i in range(len(P) - 1):
        d = P[i + 1] - P[i]
        t = max(0.0, min(1.0, (q - P[i]).dot(d) / max(1e-12, d.length_squared)))
        far = (P[i] + d * t - q).length_squared
        if far < best:
            best, at = far, (i + t) / (len(P) - 1)
    return at


LINES = {"Tail": along(catmull(TAIL, 6), 40)}
for s_ in (-1, 1):
    LINES["Lock" + side(s_)] = along(catmull(lock_way(s_), 6), 24)
    LINES["Ribbon" + side(s_)] = along(catmull(ribbon_way(s_), 6), 24)


def hangs(tag, q):
    """What a vertex hangs on: {bone: how much}."""
    L = tag[-2:] if tag[-2:-1] == "." else ""
    if tag == "Tail":
        t = share(LINES["Tail"], q)
        a, b, c, k = ease((t - 0.14) / 0.16), ease((t - 0.38) / 0.16), ease((t - 0.64) / 0.16), ease((t - 0.005) / 0.05)
        return {"Head": 1 - k, "TailA": k * (1 - a), "TailB": k * a * (1 - b), "TailC": k * a * b * (1 - c), "TailD": k * a * b * c}
    if tag.startswith("Lock"):
        t = share(LINES[tag], q)
        a, b = ease((t - 0.20) / 0.16), ease((t - 0.54) / 0.16)
        return {"Head": 1 - a, "LockA" + L: a * (1 - b), "LockB" + L: a * b}
    if tag.startswith("Ribbon"):
        t = share(LINES[tag], q)
        a, b = ease(t / 0.12), ease((t - 0.40) / 0.20)
        return {"Hips": 1 - a, "RibbonA" + L: a * (1 - b), "RibbonB" + L: a * b}
    if tag.startswith("Arm"):
        s = -1 if L == ".L" else 1
        A = [on(s, SHOULDER), on(s, ELBOW), on(s, WRIST)]
        t = share(A, q)
        k = ease((t - 0.41) / 0.18)
        return {"Arm" + L: 1 - k, "Fore" + L: k}
    if tag.startswith("Leg"):
        k = ease((KNEE.y + 0.045 - q.y) / 0.09)
        return {"Leg" + L: 1 - k, "Shin" + L: k}
    if tag.startswith("Shin"):
        k = ease((ANKLE.y + 0.030 - q.y) / 0.05)
        return {"Shin" + L: 1 - k, "Foot" + L: k}
    if tag == "Neck":
        k = ease((q.y - 1.200) / 0.055)
        return {"Spine": 1 - k, "Head": k}
    if tag == "Trunk":
        k = ease((q.y - 0.925) / 0.060)
        return {"Hips": 1 - k, "Spine": k}
    if tag == "Belt":
        return {"Hips": 0.6, "Spine": 0.4}
    if tag == "Points":
        return {"Spine": 0.55, "Arm.R": 0.45}
    if tag == "Skirt":
        k = ease((0.945 - q.y) / 0.080)
        h = math.hypot(q.x, q.z) + 1e-6
        c, s = q.x / h, q.z / h
        w = {"Skirt.R": max(0, c) ** 2, "Skirt.L": max(0, -c) ** 2, "Skirt.F": max(0, s) ** 2, "Skirt.B": max(0, -s) ** 2}
        return {"Hips": 1 - k, **{b: v * k for b, v in w.items()}}
    return {tag: 1.0}


def rig(obs):
    B = bones()
    arm = bpy.data.armatures.new("Zana")
    ob = bpy.data.objects.new("Zana", arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (a, b, up) in B.items():
        e = arm.edit_bones.new(n)
        e.head, e.tail = U(a), U(b)
        if up:
            e.parent = arm.edit_bones[up]
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.show_in_front = True
    for o in obs:
        if o.name in B:                                        # (a wing: all of it on its own bone)
            o.vertex_groups.new(name=o.name).add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
        else:
            tags, part = o["tags"], o.data.attributes["part"].data
            for v in o.data.vertices:
                w = {b: k for b, k in hangs(tags[part[v.index].value - 1], back(v.co)).items() if k > 0.01}
                total = sum(w.values())
                for bone, k in w.items():
                    assert bone in B, bone
                    (o.vertex_groups.get(bone) or o.vertex_groups.new(name=bone)).add([v.index], k / total, "REPLACE")
        o.modifiers.new("Skeleton", "ARMATURE").object = ob
        o.parent = ob
    # the skeleton first, then the Subdivision: joints bend round
    for o in obs:
        bpy.context.view_layer.objects.active = o
        while o.modifiers.find("Skeleton") > 0:
            bpy.ops.object.modifier_move_up(modifier="Skeleton")
    return ob
