"""The jungle (2026-12-23): the old valley's plants with its paint (cool dark teal below, lime where the sun is), built anew so that they hold
together: a leaf is a closed thin lens that starts inside its stalk, a branch starts inside its trunk and ends inside its crown, a flower's stem
begins in the leaves it stands in, and everything reaches into the ground.

Each has a plainer twin for the distance, "<name> Far": the same places, fewer corners (LOW)."""
import math
import random

from mathutils import Matrix, Vector

import vk
from vk import Cage, mix, ramp, rgb, spot

LOW = False
UP = Vector((0, 1, 0))


def seg(n, lowest, k=0.55):
    return n if not LOW else max(lowest, int(round(n * k)))


def way(a):
    """An angle about the upright, as a direction (degrees; 0 right, 90 ahead)."""
    return Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))


# ---- the parts

def puff(p, at, r, paint, seed=0, around=16, along=10, amp=0.035, under=0.80, sway=0.0, tag=None):
    """A soft ball of leaves (or cloud): round on top, flatter below."""
    around, along = seg(around, 8), seg(along, 5, 0.55)
    rows = []
    for i in range(along + 1):
        v = math.pi * i / along
        row = []
        for j in range(1 if i in (0, along) else around):
            u = 2 * math.pi * (j + 0.5 * (i % 2)) / around
            d = Vector((math.cos(u) * math.sin(v), math.cos(v), math.sin(u) * math.sin(v)))
            k = 1 + amp * 1.9 * spot(d, 1.35, seed)
            row.append((at[0] + d.x * r[0] * k, at[1] + d.y * r[1] * k * (under if d.y < 0 else 1.0), at[2] + d.z * r[2] * k))
        rows.append(row)
    return p.rows(rows, paint=paint, sway=sway, tag=tag)


def crown(p, balls, y0, y1, seed, stops="leaf", sway=0.35, amp=0.035, around=16, along=10, own=0.55):
    """Puffs melting into one crown: each lit from its own foot to its own top, and the whole from low to high."""
    for i, (at, r) in enumerate(balls):
        r = r if isinstance(r, tuple) else (r, r, r)

        def rule(q, n, a, b, at=at, r=r, i=i):
            mine = 0.5 + 0.5 * (q.y - at[1]) / r[1]
            whole = (q.y - y0) / (y1 - y0)
            return ramp(stops, own * mine + (1 - own) * whole + 0.10 * spot(q, 1.1, seed + i) - 0.02)
        puff(p, at, r, rule, seed + i * 3, around, along, amp, sway=sway)


def feather(p, root, out, length, width, rise, droop, stops="fern", teeth=7, thick=0.022, sway=1.0, dark=0.0):
    """A frond: a bent rib with its leaflets as teeth swept toward the tip. Closed, dark at its root, its rib lighter."""
    out = Vector(out).normalized()
    side = UP.cross(out).normalized()
    root = Vector(root)

    def mid(t):
        return root + out * length * (t - 0.10 * t * t) + UP * length * (rise * t - droop * t * t)
    rows, along = [], []
    n = teeth if not LOW else 0
    steps = [(0.0, 0.10)]
    if n:
        for k in range(n):
            t0, t1 = 0.10 + 0.86 * k / n, 0.10 + 0.86 * (k + 1) / n
            w = math.sin(math.pi * (0.14 + 0.80 * (k + 0.6) / n)) ** 0.75
            steps += [(t0, 0.42 * w), (t0 + (t1 - t0) * 0.78, w * (1 - 0.55 * ((k + 1) / n) ** 5))]
    else:
        steps += [(t, 0.80 * math.sin(math.pi * (0.14 + 0.80 * t)) ** 0.75) for t in (0.28, 0.55, 0.80)]
    for k, (t, w) in enumerate(steps):
        c = mid(t)
        f = (mid(min(1.0, t + 0.02)) - mid(max(0.0, t - 0.02))).normalized()
        u = f.cross(side) if f.cross(side).y > 0 else side.cross(f)
        sweep = f * (0.055 * length if (n and k % 2 == 0 and k > 0) else 0.0)
        hang = -UP * w * width * 0.22
        rows.append([tuple(c + side * w * width + sweep + hang), tuple(c + u * thick), tuple(c - side * w * width + sweep + hang), tuple(c - u * thick)])
        along.append(t)
    rows.append([tuple(mid(1.0))])
    along.append(1.0)

    def rule(q, nn, i, j):
        t = along[i]
        c = ramp(stops, 0.10 - dark + 0.78 * t + (0.16 if j in (0, 2) else 0.0) + 0.06 * spot(q, 1.6, 3))
        return mix(c, "#D9EF9A", 0.32 * (1 - t)) if j == 1 and 0 < i < len(along) - 1 else mix(c, "#1D5F55", 0.35) if j == 3 else c
    p.rows(rows, paint=rule, sway=lambda q, nn, i, j: sway * along[i] ** 1.3)


def heart(p, tip, out, tilt, size, seed, sway=0.8):
    """An elephant ear: a heart-shaped leaf hung by its notch, its middle line pale, its rim lifted."""
    out = Vector(out).normalized()
    f = (out * math.cos(tilt) - UP * math.sin(tilt)).normalized()
    side = UP.cross(out).normalized()
    u = side.cross(f)
    u = u if u.y > 0 else -u
    prof = [(0.00, -0.17, 0.20), (0.09, -0.10, 0.40), (0.24, 0.12, 0.50), (0.46, 0.38, 0.455), (0.68, 0.63, 0.32), (0.86, 0.84, 0.155)]
    if LOW:
        prof = [prof[0], prof[2], prof[4]]
    rows = []
    for a, b, w in prof:
        c = Vector(tip) + f * a * size - UP * 0.16 * size * a * a
        e = Vector(tip) + f * b * size - UP * 0.16 * size * b * b + u * w * 0.16 * size
        rows.append([tuple(e + side * w * size), tuple(c + u * 0.012 * size), tuple(e - side * w * size), tuple(c - u * 0.020 * size)])
    rows.append([tuple(Vector(tip) + f * size - UP * 0.16 * size)])

    def rule(q, n, i, j):
        t = prof[i][0] if i < len(prof) else 1.0
        if j == 1 and i < len(prof):
            return mix(ramp("leaf", 0.62 + 0.2 * t), "#D3EC94", 0.45)
        c = ramp("leaf", 0.36 + 0.30 * t + (0.13 if j in (0, 2) else -0.22) + 0.10 * spot(q, 1.2, seed))
        return c
    p.rows(rows, paint=rule, sway=sway)


def grass(p, at, blades, tall, spread, seed, sway=0.6):
    """Blades from one root: dark where they start, lime at the tips."""
    rnd = random.Random(seed)
    for k in range(seg(blades, 4)):
        a = rnd.uniform(0, 360)
        o, h = way(a), rnd.uniform(*tall)
        r = Vector(at) + o * spread * rnd.uniform(0.15, 0.6)
        s = UP.cross(o) * (0.030 + 0.018 * h)
        lean = o * h * rnd.uniform(0.15, 0.55)
        base = r - UP * 0.05
        rows = [[tuple(base - s), tuple(base + s), tuple(base + o * 0.03)]]
        rows.append([tuple(r + lean * 0.35 - s * 0.85 + UP * h * 0.55), tuple(r + lean * 0.35 + s * 0.85 + UP * h * 0.55), tuple(r + lean * 0.35 + o * 0.026 + UP * h * 0.52)])
        rows.append([tuple(r + lean + UP * h)])
        tone = rnd.uniform(-0.12, 0.08)
        p.rows(rows, cap0=False, paint=lambda q, n, i, j, tone=tone: ramp("grass", (0.05, 0.55, 1.0)[i] + tone), sway=lambda q, n, i, j: sway * (0, 0.4, 1.0)[i])


PETALS = {"pink": "Petal Pink", "yellow": "Petal Sun", "white": "Petal White", "coral": "Petal Coral", "lilac": "Petal Lilac"}


def flower(p, foot, stem, colour, r=0.10, lean=(0, 0), turn=0.0, sway=0.5):
    """A stem out of the ground (or the leaves) and one closed five-petalled bloom looking up at the runner."""
    foot = Vector(foot)
    head = foot + Vector((lean[0], stem, lean[1]))
    if not LOW:
        p.tube([tuple(foot - UP * 0.06), tuple(foot.lerp(head, 0.55) + Vector((lean[0], 0, lean[1])) * 0.2), tuple(head)], [0.016, 0.013, 0.014], around=3, caps=False,
               paint=lambda q, n, i, j: ramp("grass", 0.15 + 0.35 * i), sway=lambda q, n, i, j: sway * i / 2)
    m = Matrix.Rotation(math.radians(-34), 3, "X") @ Matrix.Rotation(math.radians(turn), 3, "Y")     # (tilted toward whoever comes running)
    pt = lambda x, y, z: tuple(head + m @ Vector((x, y, z)))
    ring = []
    for j in range(5):
        for a, k, h in (((0.0, 0.52, 0.0), (0.33, 0.97, 0.10), (0.67, 0.97, 0.10)) if not LOW else ((0.0, 0.55, 0.0), (0.5, 1.05, 0.10))):
            u = 2 * math.pi * (j + a) / 5
            ring.append(pt(math.cos(u) * r * k, r * h, math.sin(u) * r * k))
    outer = 3 if not LOW else 2
    base = vk.COLOURS[PETALS[colour]]
    p.rows([[pt(0, r * 0.16, 0)], ring, [pt(0, -r * 0.20, 0)]], paint=lambda q, nn, i, j: rgb(base) if i == 1 and j % outer else mix(base, "#C2487E" if colour in ("pink", "lilac") else "#E0703C", 0.35), sway=sway)
    if not LOW:
        p.egg(pt(0, r * 0.14, 0), (r * 0.27, r * 0.20, r * 0.27), "Petal Heart" if colour != "yellow" else "Petal Coral", around=6, along=3, sway=sway)


def toadstool(p, foot, h, r, lean=(0.0, 0.0), cap=("#C93A2C", "#FF7B4A")):
    """A mushroom: a stem with a foot, a cap with its rim turned under, cream spots set into it."""
    f = Vector(foot)
    top = f + Vector((lean[0], h, lean[1]))
    p.tube([tuple(f - UP * 0.05), tuple(f + UP * 0.05), tuple(f.lerp(top, 0.6)), tuple(top + UP * r * 0.15)], [r * 0.44, r * 0.36, r * 0.27, r * 0.26], around=seg(8, 5), caps=False,
           paint=lambda q, n, i, j: mix("#D9B994", "#FFF4DF", i / 2))
    n = seg(12, 7)
    rows = [[tuple(top - UP * r * 0.02)]]
    for k, (a, y) in enumerate(((0.55, -0.05), (0.96, -0.07), (1.04, 0.05), (0.90, 0.34), (0.55, 0.62))):
        rows.append([tuple(top + Vector((math.cos(2 * math.pi * j / n) * r * a, r * y, math.sin(2 * math.pi * j / n) * r * a))) for j in range(n)])
    rows.append([tuple(top + UP * r * 0.72)])
    p.rows(rows, paint=lambda q, nn, i, j: mix("#E7C9A6", "#F6E3C4", i / 2) if i < 2 else mix(cap[0], cap[1], (i - 2) / 4))
    if not LOW:
        for a, e in ((20, 0.62), (105, 0.40), (170, 0.66), (250, 0.45), (315, 0.55), (60, 1.25)):
            d = way(a) * math.cos(e) + UP * math.sin(e)
            c = top + Vector((d.x * r * 0.93, d.y * r * 0.70, d.z * r * 0.93))
            p.egg(tuple(c), (r * 0.17, r * 0.10, r * 0.17), "Cap Spot", turn=d.to_track_quat("Y", "Z").to_matrix(), around=6, along=3)


def stone(p, at, r, seed, moss=0.66, around=14, along=9, amp=0.13, stops="rock"):
    """A stone sunk into the ground: broad soft faces, pale on top, moss where rain stays."""
    around, along = seg(around, 7), seg(along, 5, 0.6)
    rows = []
    for i in range(along + 1):
        v = math.pi * i / along
        row = []
        for j in range(1 if i in (0, along) else around):
            u = 2 * math.pi * (j + 0.5 * (i % 2)) / around
            d = Vector((math.cos(u) * math.sin(v), math.cos(v), math.sin(u) * math.sin(v)))
            k = 1 + amp * (1.4 * spot(d, 1.1, seed) + 0.6 * spot(d, 2.3, seed + 5))
            # (a stone is squarer than a ball)
            sq = (abs(d.x) ** 3.2 + abs(d.y) ** 3.2 + abs(d.z) ** 3.2) ** (-1 / 3.2)
            row.append((at[0] + d.x * r[0] * k * sq, at[1] + d.y * r[1] * k * sq, at[2] + d.z * r[2] * k * sq))
        rows.append(row)

    def rule(q, n, i, j):
        c = ramp(stops, 0.16 + 0.34 * (q.y - at[1] + r[1]) / (2 * r[1]) + 0.40 * max(0.0, n.y) + 0.14 * spot(q, 0.9, seed) - 0.10 * max(0.0, n.x))
        k = vk.ease((n.y - moss + 0.22 * spot(q, 1.0, seed + 9)) / 0.16)
        return mix(c, ramp("leaf", 0.62 + 0.25 * n.y + 0.14 * spot(q, 1.7, seed)), k)
    return p.rows(rows, paint=rule)


def bark(stops, y0, y1, seed=0, stripes=0.13):
    """Bark: grooves darker than ridges, dark at the foot."""
    return lambda q, n, i, j: ramp(stops, 0.10 + 0.72 * (q.y - y0) / (y1 - y0) - stripes * (j % 2) + 0.12 * spot(q, 1.8, seed))


# ---- near the path

def tuft():
    p = Cage("Tuft")
    grass(p, (0, 0, 0), 11, (0.22, 0.46), 0.20, 3)
    return p.finish(0)


def tall_grass():
    p = Cage("GrassTall")
    grass(p, (0, 0, 0), 14, (0.45, 0.85), 0.30, 5, 0.9)
    grass(p, (0.32, 0, 0.18), 8, (0.30, 0.55), 0.20, 8, 0.8)
    return p.finish(0)


def flower_patch(name, colours, seed):
    p = Cage(name)
    rnd = random.Random(seed)
    grass(p, (0, 0, 0), 8, (0.18, 0.32), 0.42, seed)
    for k in range(7):
        a, r = 360 * k / 7 + rnd.uniform(-20, 20), rnd.uniform(0.12, 0.50)
        o = way(a) * r
        flower(p, (o.x, 0, o.z), rnd.uniform(0.24, 0.42), colours[k % len(colours)], rnd.uniform(0.095, 0.130), (o.x * 0.12, o.z * 0.12), rnd.uniform(0, 72))
    return p.finish(0)


def fern(name="Fern", size=1.0, n=8, seed=2):
    p = Cage(name)
    rnd = random.Random(seed)
    for k in range(seg(n, 6, 0.7)):
        a = 360 * k / seg(n, 6, 0.7) + rnd.uniform(-9, 9)
        o = way(a)
        L = size * rnd.uniform(0.92, 1.12)
        feather(p, (o.x * 0.03, -0.06, o.z * 0.03), o, L, L * 0.21, rnd.uniform(1.25, 1.50), rnd.uniform(1.02, 1.18), "fern", 5, 0.020 * size)
    # the young ones in the middle, still upright
    for k in range(2 if not LOW else 1):
        o = way(40 + 170 * k)
        feather(p, (o.x * 0.02, -0.04, o.z * 0.02), o, size * 0.62, size * 0.10, 1.55, 0.75, "fern", 3, 0.016 * size, dark=-0.15)
    return p.finish(0)


def giant_leaf(name="GiantLeaf", size=1.0, n=7, seed=21):
    p = Cage(name)
    rnd = random.Random(seed)
    for k in range(n):
        a = 360 * k / n + rnd.uniform(-14, 14)
        o = way(a)
        # the tall ones stand in the middle, the low ones lean out: every leaf has its own room
        h, reach = (size * rnd.uniform(1.25, 1.60), size * rnd.uniform(0.22, 0.40)) if k % 2 else (size * rnd.uniform(0.62, 0.90), size * rnd.uniform(0.62, 0.85))
        tip = o * reach + UP * h
        p.tube([(o.x * 0.05, -0.1, o.z * 0.05), tuple(o * reach * 0.22 + UP * h * 0.55), tuple(o * reach * 0.62 + UP * h * 0.93), tuple(tip + o * size * 0.05)], [0.050 * size, 0.040 * size, 0.032 * size, 0.020 * size], around=seg(6, 4), caps=False,
               paint=lambda q, nn, i, j: ramp("fern", 0.18 + 0.22 * i), sway=lambda q, nn, i, j: 0.25 * i)
        heart(p, tip, o, rnd.uniform(0.22, 0.50), size * rnd.uniform(0.78, 1.02), seed + k)
    return p.finish(0)


def bush(name="Bush", size=1.0, seed=10, wear=None):
    p = Cage(name)
    s = size
    balls = [((0, 0.50 * s, 0), (0.78 * s, 0.62 * s, 0.72 * s)), ((0.58 * s, 0.36 * s, 0.16 * s), (0.52 * s, 0.46 * s, 0.50 * s)), ((-0.56 * s, 0.38 * s, 0.10 * s), (0.54 * s, 0.48 * s, 0.52 * s)),
             ((0.10 * s, 0.36 * s, -0.46 * s), (0.54 * s, 0.44 * s, 0.46 * s)), ((-0.06 * s, 0.92 * s, 0.05 * s), (0.50 * s, 0.42 * s, 0.48 * s))]
    crown(p, balls, 0.0, 1.35 * s, seed, "leaf", sway=0.22, around=15, along=9)
    if wear:
        rnd = random.Random(seed)
        done = 0
        while done < 11:
            at, r = balls[rnd.randrange(len(balls))]
            e = rnd.uniform(0.05, 1.05)
            d = way(rnd.uniform(185, 355)) * math.cos(e) + UP * math.sin(e)      # (the side one sees)
            q = Vector(at) + Vector((d.x * r[0], d.y * r[1], d.z * r[2]))
            if any(((q - Vector(b)).x / c[0]) ** 2 + ((q - Vector(b)).y / c[1]) ** 2 + ((q - Vector(b)).z / c[2]) ** 2 < 0.96 for b, c in balls if b != at):
                continue
            if wear == "berries":
                p.egg(tuple(q), (0.070 * s,) * 3, "Berry", around=seg(7, 5), along=seg(5, 3), sway=0.22)
            else:
                flower(p, q - d * 0.05, 0.07, ("white", "pink", "yellow")[done % 3], 0.105 * s, (d.x * 0.08, d.z * 0.08), rnd.uniform(0, 72), 0.22)
            done += 1
    return p.finish(0)


def flower_bed(name="FlowerBed", seed=31, colours=("pink", "yellow", "white", "coral", "lilac")):
    p = Cage(name)
    rnd = random.Random(seed)
    balls = [((0, 0.10, 0), (0.60, 0.26, 0.46)), ((0.56, 0.08, 0.08), (0.42, 0.21, 0.36)), ((-0.56, 0.08, -0.05), (0.44, 0.22, 0.36))]
    crown(p, balls, -0.1, 0.40, seed, "leaf", sway=0.1, around=13, along=7)
    for k in range(12):
        at, r = balls[(k * 2 + k // 3) % 3]
        a, d = rnd.uniform(0, 360), rnd.uniform(0.1, 0.78)
        o = way(a) * d
        y = at[1] + r[1] * math.sqrt(1 - d * d)
        flower(p, (at[0] + o.x * r[0], y, at[2] + o.z * r[2]), rnd.uniform(0.09, 0.20), colours[k % len(colours)], rnd.uniform(0.095, 0.125), (o.x * 0.05, o.z * 0.05), rnd.uniform(0, 72), 0.35)
    return p.finish(0)


def mushrooms():
    p = Cage("Mushrooms")
    toadstool(p, (0, 0, 0), 0.34, 0.24, (0.02, 0.0))
    toadstool(p, (0.30, 0, 0.10), 0.22, 0.16, (0.04, 0.0))
    toadstool(p, (-0.22, 0, -0.12), 0.15, 0.12, (-0.03, 0.0))
    grass(p, (0.05, 0, 0.14), 7, (0.14, 0.28), 0.34, 5)
    return p.finish(0)


def rock_small():
    p = Cage("RockSmall")
    stone(p, (0, 0.18, 0), (0.50, 0.32, 0.42), 4, 0.80, 11, 7)
    stone(p, (0.52, 0.09, -0.10), (0.24, 0.17, 0.22), 7, 1.2, 9, 5)
    grass(p, (-0.36, 0, -0.26), 7, (0.14, 0.28), 0.22, 9)
    return p.finish(0)


def rock_big(name="RockBig", r=(1.45, 1.10, 1.15), seed=11):
    p = Cage(name)
    stone(p, (0, r[1] * 0.62, 0), r, seed, 0.70, 18, 12)
    stone(p, (r[0] * 0.86, r[1] * 0.22, -r[2] * 0.48), (r[0] * 0.42, r[1] * 0.40, r[2] * 0.44), seed + 1, 0.78, 12, 8)
    for k in range(3):
        o = way(200 + 45 * k)
        feather(p, (o.x * r[0] * 0.80, -0.05, o.z * r[2] * 0.90), o, 0.80, 0.15, 1.0, 0.95, "fern", 5)
    grass(p, (-r[0] * 0.70, 0, -r[2] * 0.74), 8, (0.20, 0.40), 0.40, seed)
    return p.finish(0)


# ---- trees

def tree_round(name="TreeRound", s=1.0, seed=7):
    p = Cage(name)
    p.tube([(0, -0.35, 0), (0.0, 0.10, 0), (0.05 * s, 0.55 * s, 0.02), (0.10 * s, 1.5 * s, 0.04), (-0.02, 2.5 * s, 0), (0.04, 3.6 * s, 0)], [0.62 * s, 0.46 * s, 0.33 * s, 0.26 * s, 0.22 * s, 0.16 * s],
           around=seg(12, 6), groove=0.10, caps=False, paint=bark("bark", -0.2, 3.2 * s, seed))
    balls = [((0, 4.25 * s, 0), (1.62 * s, 1.36 * s, 1.58 * s)), ((1.25 * s, 3.72 * s, -0.25 * s), 1.02 * s), ((-1.22 * s, 3.80 * s, -0.10 * s), (1.12 * s, 0.98 * s, 1.08 * s)), ((0.25 * s, 3.55 * s, -1.02 * s), (1.02 * s, 0.86 * s, 0.96 * s)),
             ((-0.35 * s, 3.95 * s, 1.0 * s), 1.02 * s), ((0.12 * s, 5.15 * s, -0.10 * s), (1.10 * s, 0.92 * s, 1.06 * s))]
    if not LOW:
        for tip in ((1.10, 3.45, -0.22), (-1.05, 3.50, -0.08), (0.22, 3.25, -0.85)):
            p.tube([(0.03, 2.35 * s, 0), (tip[0] * 0.55 * s, 2.85 * s, tip[2] * 0.55 * s), (tip[0] * s, tip[1] * s, tip[2] * s)], [0.15 * s, 0.11 * s, 0.07 * s], around=6, caps=False, paint=bark("bark", 0.0, 4.2 * s, seed))
    crown(p, balls if not LOW else balls[:4] + balls[5:], 2.7 * s, 6.0 * s, seed, "leaf")
    return p.finish(0)


def araucaria(name="Araucaria", height=9.0, seed=9):
    """The Jurassic's own tree: a straight mast, tiers of upturned branches, each carrying its cushions."""
    p = Cage(name)
    rnd = random.Random(seed)
    p.tube([(0, -0.35, 0), (0, 0.15, 0), (0, 0.8, 0), (0, height * 0.45, 0), (0, height * 0.98, 0)], [0.56, 0.42, 0.33, 0.27, 0.13], around=seg(10, 6), groove=0.08, caps=False, paint=bark("bark", -0.3, height, seed))
    tiers = 5
    for t in range(tiers):
        y = height * (0.44 + 0.50 * t / (tiers - 1))
        span = 2.65 * (1 - 0.58 * t / (tiers - 1))
        n = 5 if t < 3 else 4
        for k in range(n):
            o = way(360 * k / n + t * 41 + rnd.uniform(-8, 8))
            a, m, e = UP * (y - 0.10), UP * (y - 0.02) + o * span * 0.55, UP * (y + 0.42) + o * span
            p.tube([tuple(a), tuple(m), tuple(e)], [0.095, 0.070, 0.045], around=seg(5, 3), caps=False, paint=bark("bark", 0.0, height * 1.1, seed, 0.0), sway=lambda q, nn, i, j: 0.14 * i)
            r = 0.62 * (1 - 0.30 * t / (tiers - 1))
            crown(p, [(tuple(e + UP * 0.10), (r, r * 0.56, r))] + ([(tuple(m + UP * 0.16 + o * 0.1), (r * 0.66, r * 0.38, r * 0.66))] if not LOW else []), y - 0.1, y + 0.9, seed + t * 7 + k, "dark", 0.30, 0.03, 10, 6, 0.85)
    crown(p, [((0, height + 0.05, 0), (0.80, 0.46, 0.80)), ((0.1, height + 0.40, 0), (0.46, 0.34, 0.46))], height - 0.4, height + 0.75, seed + 90, "dark", 0.30, 0.05, 11, 6, 0.8)
    return p.finish(0)


def palm(name="Palm", height=5.6, lean=1.1, seed=7):
    p = Cage(name)
    rnd = random.Random(seed)
    n = seg(13, 6)
    pts, rad = [(0, -0.35, 0)], [0.44]
    for i in range(n):
        t = i / (n - 1)
        pts.append((lean * t ** 1.7, height * t, 0))
        rad.append((0.33 - 0.15 * t ** 0.7) * (1.10 if i % 2 == 0 else 0.93))       # rings where old leaves sat
    p.tube(pts, rad, around=seg(9, 6), caps=False, paint=lambda q, nn, i, j: ramp("palmbark", 0.12 + 0.60 * q.y / height + (0.16 if i % 2 else -0.10)))
    top = Vector((lean, height, 0))
    k = seg(10, 7)
    for i in range(k):
        a = 360 * i / k + rnd.uniform(-8, 8)
        feather(p, tuple(top - UP * 0.10 + way(a) * 0.04), way(a), 2.55 * rnd.uniform(0.92, 1.08), 0.42, rnd.uniform(0.42, 0.66), rnd.uniform(0.86, 1.04), "palm", 7, 0.04)
    for i in range(3 if not LOW else 0):
        feather(p, tuple(top), way(30 + 120 * i), 1.5, 0.26, 1.25, 0.80, "palm", 5, 0.035, dark=-0.12)
    for a in (200, 290, 345):
        o = way(a) * 0.24
        p.egg((top.x + o.x, top.y - 0.20, top.z + o.z), (0.18, 0.20, 0.18), around=seg(8, 5), along=seg(6, 4), paint=lambda q, nn, i, j: mix("#6B4128", "#A56C3E", 0.5 + 0.5 * nn.y))
    return p.finish(0)


def tree_fern(name="TreeFern", height=3.4, n=12, seed=3, size=2.2):
    p = Cage(name)
    rnd = random.Random(seed)
    m = seg(9, 5)
    pts, rad = [(0, -0.35, 0)], [0.42]
    for i in range(m):
        t = i / (m - 1)
        pts.append((0.16 * math.sin(t * 2.4), height * t, 0.05 * t))
        rad.append((0.31 - 0.11 * t) * (1.08 if i % 2 == 0 else 0.94))
    p.tube(pts, rad, around=seg(9, 6), groove=0.07, caps=False, paint=bark("bark", -0.4, height * 1.35, seed, 0.16))
    top = Vector(pts[-1])
    k = seg(n, 7, 0.65)
    for i in range(k):
        a = 360 * i / k + rnd.uniform(-7, 7)
        feather(p, tuple(top - UP * 0.10 + way(a) * 0.05), way(a), size * rnd.uniform(0.92, 1.08), size * 0.17, rnd.uniform(0.62, 0.88), rnd.uniform(0.84, 1.0), "fern", 7, 0.035)
    for i in range(4 if not LOW else 0):
        feather(p, tuple(top), way(20 + 90 * i), size * 0.62, size * 0.10, 1.35, 0.85, "fern", 5, 0.03, dark=-0.15)
    return p.finish(0)


def cycad(name="Cycad", h=1.35, seed=5, size=1.55):
    """A stout pineapple of a trunk under a shock of stiff fronds."""
    p = Cage(name)
    rnd = random.Random(seed)
    m, a_ = seg(8, 4), seg(12, 7)
    rows = [[(math.cos(2 * math.pi * j / a_) * 0.44, -0.3, math.sin(2 * math.pi * j / a_) * 0.44) for j in range(a_)]]
    for i in range(m):
        t = i / (m - 1)
        r = 0.42 * (1 + 0.24 * math.sin(math.pi * (0.15 + 0.75 * t))) * (1 - 0.18 * t)
        rows.append([(math.cos(2 * math.pi * (j + 0.5 * (i % 2)) / a_) * r * (1.05 if i % 2 else 0.97), h * t, math.sin(2 * math.pi * (j + 0.5 * (i % 2)) / a_) * r * (1.05 if i % 2 else 0.97)) for j in range(a_)])
    p.rows(rows, paint=lambda q, nn, i, j: ramp("cycad", 0.20 + 0.55 * q.y / h + (0.16 if i % 2 else -0.14)))
    top = Vector((0, h - 0.05, 0))
    k = seg(12, 8, 0.65)
    for i in range(k):
        a = 360 * i / k + rnd.uniform(-6, 6)
        feather(p, tuple(top + way(a) * 0.12), way(a), size * rnd.uniform(0.92, 1.08), size * 0.14, rnd.uniform(0.75, 1.05), rnd.uniform(0.78, 0.95), "palm", 6, 0.03, sway=0.6)
    for i in range(5 if not LOW else 0):
        feather(p, tuple(top + way(36 + 72 * i) * 0.05), way(36 + 72 * i), size * 0.66, size * 0.10, 1.6, 0.70, "palm", 5, 0.03, sway=0.5, dark=-0.12)
    p.egg((0, h + 0.12, 0), (0.17, 0.34, 0.17), around=seg(8, 5), along=seg(6, 4), paint=lambda q, nn, i, j: mix("#D98A2B", "#FFD45C", 0.5 + 0.5 * nn.y))
    return p.finish(0)


def thicket(name, seed, wide=11.0):
    """The forest behind: a few trees and what grows under them, as one. Every trunk goes down to the ground."""
    p = Cage(name)
    rnd = random.Random(seed)
    n = 5
    for k in range(n):
        x, z = -wide / 2 + wide * (k + 0.5) / n + rnd.uniform(-0.6, 0.6), rnd.uniform(-1.6, 1.6)
        h = rnd.uniform(4.6, 7.4)
        p.tube([(x, -0.8, z), (x + 0.1, h * 0.35, z), (x, h * 0.97, z)], [0.46, 0.27, 0.18], around=seg(7, 5), caps=False, paint=bark("bark", -0.5, h, seed + k, 0.0))
        r = rnd.uniform(1.45, 2.0)
        crown(p, [((x, h, z), (r, r * 0.92, r)), ((x + r * 0.70, h - r * 0.45, z - 0.5), (r * 0.72, r * 0.62, r * 0.72)), ((x - r * 0.72, h - r * 0.35, z - 0.3), (r * 0.70, r * 0.62, r * 0.70))], h - r * 1.1, h + r, seed + k * 5, "far", 0.25, 0.035, 12, 7)
    # under them, in heaps, never in a row
    for k in range(4):
        x, z, r = -wide / 2 + wide * (k + 0.5) / 4 + rnd.uniform(-0.9, 0.9), rnd.uniform(-3.0, -0.4), rnd.uniform(1.0, 1.6)
        crown(p, [((x, r * 0.42, z), (r, r * 0.86, r * 0.9)), ((x + r * rnd.choice((-0.9, 0.9)), r * 0.26, z - rnd.uniform(0.1, 0.7)), (r * 0.66, r * 0.55, r * 0.62))], -0.6, 2.2, seed + 50 + k, "far", 0.12, 0.035, 12, 7)
    return p.finish(0)


SCENERY = {
    "Tuft": tuft, "GrassTall": tall_grass, "FlowersA": lambda: flower_patch("FlowersA", ("pink", "white", "yellow"), 6), "FlowersB": lambda: flower_patch("FlowersB", ("coral", "yellow", "lilac", "white"), 9),
    "Fern": fern, "FernBig": lambda: fern("FernBig", 1.75, 10, 5), "GiantLeaf": giant_leaf, "GiantLeafBig": lambda: giant_leaf("GiantLeafBig", 1.35, 9, 27),
    "Bush": bush, "BushBerry": lambda: bush("BushBerry", 1.1, 12, "berries"), "BushFlower": lambda: bush("BushFlower", 0.95, 14, "flowers"),
    "FlowerBed": flower_bed, "FlowerBedSun": lambda: flower_bed("FlowerBedSun", 35, ("coral", "yellow", "white", "yellow")), "Mushrooms": mushrooms, "RockSmall": rock_small, "RockBig": rock_big,
    "TreeRound": tree_round, "Araucaria": araucaria, "Palm": palm, "PalmTall": lambda: palm("PalmTall", 7.4, -1.5, 13), "TreeFern": tree_fern, "TreeFernTall": lambda: tree_fern("TreeFernTall", 4.9, 13, 8, 2.6),
    "Cycad": cycad, "CycadBig": lambda: cycad("CycadBig", 2.0, 9, 1.9), "ThicketA": lambda: thicket("ThicketA", 17), "ThicketB": lambda: thicket("ThicketB", 23),
}


def twin(make):
    """The same thing for the distance."""
    global LOW
    LOW = True
    try:
        ob = make()
    finally:
        LOW = False
    ob.name = ob.name.split(".")[0] + " Far"
    return ob
