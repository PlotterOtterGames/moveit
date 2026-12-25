"""Look 3: a walled garden in spring: a path of flat stones between two cherry trees in blossom, a wooden gate at its end, hills behind."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import pk
from pk import Matrix, Piece, TAU, Vector, lerp, mat

GATE = 7.4


def tiles(b, x0, x1, y, z, deep, m, ridge, along="x", rows=1):
    """A little roof of round tiles over a wall, its ridge along x (or y)."""
    n = int(abs(x1 - x0) / 0.17)
    for i in range(n):
        a = lerp(x0, x1, (i + 0.5) / n)
        for s in (-1, 1):
            p = [(0.02, 0.10), (deep * 0.5, 0.045), (deep, -0.03)]
            pts = [(a, y + s * o, z + h) if along == "x" else (y + s * o, a, z + h) for o, h in p]
            b.tube(pts, 0.072, m, 8, squash=0.55, up=(0, 0, 1))
    r = [(x0, y, z + 0.13), (x1, y, z + 0.13)] if along == "x" else [(y, x0, z + 0.13), (y, x1, z + 0.13)]
    b.tube(r, 0.085, ridge, 10)


def cherry(b, foot, lean, seed, bark, blossoms, size=1.0, puffs=None):
    rnd = random.Random(seed)
    foot = Vector(foot)
    crown = []

    def branch(p, d, length, r, depth):
        pts, rad = [p], [r]
        q, dd = p.copy(), d.normalized()
        for i in range(4):
            dd = (dd + Vector((rnd.uniform(-0.28, 0.28), rnd.uniform(-0.28, 0.28), rnd.uniform(-0.08, 0.20)))).normalized()
            q = q + dd * (length / 4)
            pts.append(q.copy())
            rad.append(r * (1 - 0.13 * (i + 1)))
        b.tube(pts, rad, bark, 10 if depth < 2 else 6)
        if depth >= 2:
            crown.append((q, 0.62))
            crown.append((pts[2], 0.45))
        if depth < 3:
            for k in range(3 if depth == 0 else 2):
                a = rnd.uniform(0, TAU)
                out = Vector((math.cos(a), math.sin(a), rnd.uniform(0.15, 0.7)))
                branch(q if k < 2 else pts[3], (dd * 0.8 + out * 0.95 + lean * 0.35), length * rnd.uniform(0.66, 0.84), rad[-1] * 0.72, depth + 1)
    # the trunk, with a foot
    base = [foot + Vector((0, 0, -0.1)), foot + Vector((0, 0, 0.12)), foot + lean * 0.10 + Vector((0, 0, 0.7))]
    b.tube(base, [0.34 * size, 0.24 * size, 0.18 * size], bark, 14)
    branch(base[-1], lean + Vector((0, 0, 1.5)), 1.35 * size, 0.18 * size, 0)
    for i, (p, r) in enumerate(crown):
        for k in range(3):
            q = p + Vector((rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4), rnd.uniform(-0.15, 0.32)))
            m = blossoms[rnd.randrange(len(blossoms))]
            R = Vector((r * rnd.uniform(0.60, 0.9), r * rnd.uniform(0.60, 0.9), r * rnd.uniform(0.42, 0.62)))
            puffs.ball(q, R, m, 3, rough=0.10, seed=i * 7 + k)
            for _ in range(46):      # small tufts all over it: blossom, not a ball
                a, e = rnd.uniform(0, TAU), math.asin(rnd.uniform(-0.75, 1))
                d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
                puffs.ball(q + Vector((d.x * R.x, d.y * R.y, d.z * R.z)) * 0.98, rnd.uniform(0.05, 0.10), blossoms[rnd.randrange(len(blossoms))], 1, rough=0.15, seed=k)


def build():
    stone = mat("Path stone", "#CFC8B8", rough=0.85, wander=0.10, size=0.35)
    stone2 = mat("Path stone 2", "#BDB6A8", rough=0.85, wander=0.10, size=0.35)
    gravel = mat("Gravel", "#E9DFC9", rough=0.95, wander=0.06, size=0.25, bump=0.5, bump_size=0.03)
    moss = mat("Moss", "#8DB85A", rough=0.95, wander=0.16, size=0.7, second="#A9CB67", bump=0.4, bump_size=0.05)
    plaster = mat("Garden wall", "#FAF1E0", rough=0.95, wander=0.05, size=1.4)
    tile, ridge = mat("Tile", "#5C7480", rough=0.55, wander=0.10, size=0.4), mat("Tile ridge", "#4C626E", rough=0.55, wander=0.08)
    wood, dark = mat("Gate wood", "#A9683F", rough=0.6, wander=0.12, size=0.5), mat("Gate beam", "#7E4A30", rough=0.6, wander=0.12, size=0.5)
    bark = mat("Bark", "#6E4B42", rough=0.9, wander=0.18, size=0.25)
    pinks = [mat("Blossom " + c, c, rough=0.95, spec=0.1, wander=0.07, size=0.35, through=0.3) for c in ("#FFB0C8", "#FFD0DE", "#F78FB0")]
    granite = mat("Granite", "#B9B4AA", rough=0.9, wander=0.09, size=0.2)
    lamp = mat("Lamp paper", "#FFE3A6", glow=1.0, wander=0.04)
    bush = mat("Bush", "#5F9A56", rough=0.95, wander=0.18, size=0.4)
    azalea = mat("Azalea", "#EE6E8E", rough=0.95, wander=0.12, size=0.12)
    b = Piece("Garden")
    F = Piece("Blossom")
    # the ground: moss with soft mounds at the sides, gravel along the path
    n, m = 60, 60
    rows = []
    for j in range(m + 1):
        y = lerp(-7, 14, j / m)
        row = []
        for i in range(n + 1):
            x = lerp(-9, 9, i / n)
            e = pk.ease(1.9, 4.2, abs(x))
            row.append((x, y, -0.03 + e * (0.10 + 0.16 * pk.noise.noise(Vector((x * 0.5, y * 0.45, 3.0))))))
        rows.append(row)
    b.quads(rows, moss)
    b.box(-1.75, 1.75, -7, GATE + 0.6, -0.08, 0.0, gravel, 0.03)
    for s in (-1, 1):
        rnd = random.Random(8 + s)
        y = -6.8
        while y < GATE:
            L = rnd.uniform(0.34, 0.6)
            b.box(s * 1.76 - 0.09, s * 1.76 + 0.09, y, y + L - 0.02, -0.05, 0.075, granite, 0.03)
            y += L
    # the stones: big, flat, fitted
    rnd = random.Random(21)
    y = -6.6
    while y < GATE - 0.4:
        d = rnd.uniform(0.52, 0.78)
        cuts = [-1.22, rnd.uniform(-0.62, -0.25), rnd.uniform(0.2, 0.62), 1.22] if rnd.random() < 0.6 else [-1.22, rnd.uniform(-0.3, 0.3), 1.22]
        for a, c in zip(cuts, cuts[1:]):
            b.box(a + 0.02 + rnd.uniform(0, 0.03), c - 0.02 - rnd.uniform(0, 0.03), y + 0.018, y + d - 0.018, -0.03, 0.022 + rnd.uniform(-0.004, 0.004), stone if rnd.random() < 0.6 else stone2, 0.022, rnd.uniform(-1.2, 1.2))
        y += d
    # the walls
    for s in (-1, 1):
        b.box(s * 4.6 - 0.12, s * 4.6 + 0.12, -7, GATE + 0.3, 0, 1.55, plaster, 0.02)
        b.box(s * 4.6 - 0.15, s * 4.6 + 0.15, -7, GATE + 0.3, 0, 0.28, granite, 0.02)
        tiles(b, -7, GATE + 0.3, s * 4.6, 1.60, 0.30, tile, ridge, along="y")
        x0, x1 = sorted((s * 1.45, s * 4.6))
        b.box(x0, x1, GATE - 0.12, GATE + 0.12, 0, 1.55, plaster, 0.02)
        b.box(x0, x1, GATE - 0.15, GATE + 0.15, 0, 0.28, granite, 0.02)
        tiles(b, x0, x1, GATE, 1.60, 0.30, tile, ridge)
        for x in (s * 1.75, s * 2.9, s * 4.1):
            b.box(x - 0.05, x + 0.05, GATE - 0.145, GATE + 0.1, 0.28, 1.52, dark, 0.01)
        b.box(x0, x1, GATE - 0.14, GATE, 1.43, 1.53, dark, 0.01)
    # the gate: two posts, a beam, a roof with lifted corners, its leaves open
    for s in (-1, 1):
        b.box(s * 1.32 - 0.13, s * 1.32 + 0.13, GATE - 0.13, GATE + 0.13, 0, 2.55, dark, 0.02)
        b.box(s * 1.32 - 0.19, s * 1.32 + 0.19, GATE - 0.19, GATE + 0.19, 0, 0.16, granite, 0.03)
        # a leaf, swung back
        for k in range(5):
            b.box(s * 1.16 - 0.03, s * 1.16 + 0.03, GATE + 0.10 + k * 0.215, GATE + 0.30 + k * 0.215, 0.08, 2.10, wood, 0.012)
        for z in (0.35, 1.15, 1.9):
            b.box(s * 1.12 - 0.02, s * 1.12 + 0.02, GATE + 0.1, GATE + 1.17, z, z + 0.09, dark, 0.008)
        q = Vector((s * 0.72, GATE - 0.05, 1.94))
        b.tube([q + Vector((0, 0, 0.18)), q + Vector((0, 0, 0.42))], 0.008, dark, 6)
        b.turned([(0.06, -0.20), (0.135, -0.14), (0.165, 0.0), (0.135, 0.14), (0.06, 0.20)], lamp, q, 24)
        for z, r in ((-0.20, 0.066), (0.19, 0.066)):
            b.turned([(r, z - 0.02), (r + 0.008, z), (r, z + 0.02)], dark, q, 20)
        for z in (-0.12, -0.04, 0.04, 0.12):
            rr = 0.166 * math.sqrt(max(0.05, 1 - (z / 0.24) ** 2)) + 0.002
            b.tube([q + Vector((math.cos(TAU * i / 24) * rr, math.sin(TAU * i / 24) * rr, z)) for i in range(24)], 0.004, dark, 4, closed=True)
    b.box(-1.62, 1.62, GATE - 0.09, GATE + 0.09, 2.18, 2.36, wood, 0.02)
    b.box(-1.85, 1.85, GATE - 0.15, GATE + 0.15, 2.52, 2.72, dark, 0.025)
    N = 22
    for i in range(N):
        t = (i + 0.5) / N * 2 - 1
        x = t * 2.15
        up = 0.20 * abs(t) ** 3
        for s in (-1, 1):
            b.tube([(x, GATE + s * 0.03, 3.24 + up), (x, GATE + s * 0.42, 2.98 + up), (x, GATE + s * 0.92, 2.80 + up * 1.35)], 0.104, tile, 8, squash=0.5, up=(0, 0, 1))
            b.ball((x, GATE + s * 0.93, 2.80 + up * 1.35), (0.082, 0.03, 0.07), ridge, 2)
    b.tube([(t * 2.24, GATE, 3.31 + 0.22 * abs(t) ** 3) for t in (-1, -0.75, -0.5, -0.25, 0, 0.25, 0.5, 0.75, 1)], 0.115, ridge, 12)
    # stone lanterns
    for x, y in ((-2.35, 3.7), (2.35, 5.4)):
        q = Vector((x, y, 0.0))
        T = Matrix.Rotation(math.radians(30), 3, "Z")
        b.turned([(0.24, 0.0), (0.24, 0.09), (0.17, 0.13), (0.085, 0.18), (0.085, 0.66), (0.15, 0.72), (0.22, 0.78), (0.22, 0.84)], granite, q, 6, T)
        b.turned([(0.105, 0.84), (0.115, 1.06)], lamp, q, 6, T)
        for k in range(6):
            a = TAU * k / 6 + math.radians(30)
            c = q + Vector((math.cos(a) * 0.145, math.sin(a) * 0.145, 0))
            b.tube([c + Vector((0, 0, 0.83)), c + Vector((0, 0, 1.08))], 0.028, granite, 6)
        b.turned([(0.31, 1.07), (0.32, 1.10), (0.16, 1.24), (0.05, 1.29), (0.05, 1.33), (0.075, 1.38), (0.05, 1.45), (0.001, 1.50)], granite, q, 6, T)
    # trees, bushes, grass by the stones
    cherry(b, (-3.3, 4.9, 0.0), Vector((0.40, -0.12, 0)), 5, bark, pinks, 1.12, F)
    cherry(b, (3.35, 3.2, 0.0), Vector((-0.30, 0.10, 0)), 14, bark, pinks, 1.05, F)
    cherry(b, (-3.9, -0.6, 0.0), Vector((0.10, 0.1, 0)), 30, bark, pinks, 1.0, F)
    # more of them behind the walls, and a bough over the path
    rnd = random.Random(17)
    for cx, cy, cz, R in ((-3.2, 9.6, 2.9, 1.5), (-5.6, 8.0, 2.7, 1.5), (3.6, 9.8, 2.8, 1.6), (5.8, 7.4, 2.8, 1.5), (-6.0, 3.2, 2.6, 1.4), (6.0, 2.6, 2.7, 1.4), (-2.1, 4.6, 3.15, 0.85), (-1.5, 5.3, 3.35, 0.7), (2.0, 4.0, 3.2, 0.8)):
        for k in range(int(9 * R)):
            d = Vector((rnd.gauss(0, 0.48), rnd.gauss(0, 0.35), rnd.gauss(0, 0.26))) * R
            q, r = Vector((cx, cy, cz)) + d, R * rnd.uniform(0.26, 0.42)
            F.ball(q, (r, r, r * 0.75), pinks[rnd.randrange(3)], 3, rough=0.10, seed=k)
            for _ in range(34):
                a, e = rnd.uniform(0, TAU), math.asin(rnd.uniform(-0.9, 1))
                v = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e) * 0.75))
                F.ball(q + v * r * 0.98, rnd.uniform(0.05, 0.11), pinks[rnd.randrange(3)], 1, rough=0.15, seed=k)
    rnd = random.Random(3)
    for i, (x, y, r) in enumerate(((-2.7, 2.4, 0.42), (-3.3, 2.9, 0.5), (-2.75, 6.2, 0.45), (-3.5, 6.6, 0.55), (2.75, 1.35, 0.46), (3.4, 1.0, 0.55), (2.7, 6.5, 0.5), (3.5, 6.0, 0.6), (3.9, 4.8, 0.45), (-3.95, 1.4, 0.5))):
        b.ball((x, y, r * 0.42), (r, r, r * 0.72), bush, 3, rough=0.10, seed=i)
        if i % 2 == 0:
            for k in range(26):
                a, e = rnd.uniform(0, TAU), rnd.uniform(0.15, 1.45)
                d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e) * 0.72))
                b.ball(Vector((x, y, r * 0.42)) + d * r * 1.02, r * 0.10, azalea, 2, rough=0.2, seed=k)
    for i in range(60):
        s = rnd.choice((-1, 1))
        x, y = s * rnd.uniform(1.92, 4.2), rnd.uniform(-0.5, 7.0)
        for k in range(5):
            a = rnd.uniform(0, TAU)
            h = rnd.uniform(0.07, 0.16)
            d = Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, 0))
            b.tube([Vector((x, y, 0.0)) + d * 0.3, Vector((x, y, h * 0.6)) + d, Vector((x, y, h)) + d * 2.0], [0.012, 0.010, 0.001], moss, 4, caps=False)
    # petals: on the stones and in the air
    for i in range(420):
        x, y = rnd.uniform(-4.2, 4.2), rnd.uniform(-1.5, 7.2)
        if abs(x) < 1.3 and rnd.random() < 0.5:
            continue
        z = 0.03 if abs(x) < 1.3 else 0.012 if abs(x) < 1.7 else 0.10
        petal(b, Vector((x, y, z)), rnd, pinks[i % 3], flat=True)
    for i in range(46):
        petal(b, Vector((rnd.uniform(-3.5, 3.5), rnd.uniform(0.4, 6.0), rnd.uniform(0.3, 3.0))), rnd, pinks[i % 3])
    b.finish(sharp=40)
    F.finish(sharp=0)
    f = Piece("Far")
    for i, (x, y, rr, h, c) in enumerate(((-70, 150, 62, 34, "#7FBFB4"), (40, 170, 80, 44, "#93CCC0"), (130, 160, 60, 30, "#7FBFB4"), (-6, 80, 34, 9, "#7DBF6E"), (-52, 70, 30, 10, "#7DBF6E"), (48, 74, 32, 11, "#7DBF6E"))):
        f.ball((x, y, -3), (rr, rr * 0.4, h), mat("Hill " + c, c, rough=1, spec=0, wander=0.05, size=16), 4, rough=0.14, seed=i * 3 + 2)
    f.finish(sharp=0)


def petal(b, p, rnd, m, flat=False):
    a = rnd.uniform(0, TAU)
    T = Matrix.Rotation(a, 3, "Z") @ (Matrix.Rotation(rnd.uniform(-0.25, 0.25) if flat else rnd.uniform(-1.4, 1.4), 3, "X"))
    s = rnd.uniform(0.026, 0.042)
    o = [(0, -1), (0.55, -0.5), (0.72, 0.15), (0.45, 0.8), (0.0, 0.62), (-0.45, 0.8), (-0.72, 0.15), (-0.55, -0.5)]
    ring = [p + T @ Vector((x * s, y * s, 0.12 * s * (x * x + y * y))) for x, y in o]
    b.cap(ring, m)
    b.cap(ring, m, flip=True)


def light():
    pk.world("#FFE9E4", "#2F8FEA", 1.15)
    pk.sun((-0.62, -0.30, 0.66), 5.2, "#FFE3BC", 1.2)
    pk.area("Fill", (2.5, -5.5, 3.5), 4.0, 70, "#FFF3EA", (0, 2, 0.8))


if __name__ == "__main__":
    import hall
    args = sys.argv[sys.argv.index("--") + 1:]
    pk.clear()
    build()
    light()
    hall.fight("--empty" not in args)
    pk.camera(hall.EYE, hall.LOOK, hall.FOV)
    if "--wide" in args:
        pk.camera((3.6, -5.5, 3.2), (-0.3, 3.0, 1.0), 52)
    part = float(args[args.index("--part") + 1]) if "--part" in args else 1.0
    n = int(args[args.index("--samples") + 1]) if "--samples" in args else 128
    pk.shoot(args[0], n, part, bounces=8, view="AgX", look="AgX - Punchy", exposure=0.75)
