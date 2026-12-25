"""The things in the way (2026-12-23). A thing says by its shape and colour what to do about it, from far away:
  brown wood lying low = jump; something held high with a gap under it = duck; a big round body filling its lane = go round.
Each comes as one lane wide or, for jumping and ducking, right across the path. Their sizes are the game's rules: every obstacle's measured box goes
to RunnerTrack (Scripts/RunnerSizes.cs), so what one sees is what one hits. What grows on them (moss, mushrooms, a vine) sits in them, and never
where it would change what they say."""
import math

from mathutils import Matrix, Vector

import vk
from plants import bark, feather, flower, grass, puff, stone, toadstool, way
from vk import Cage, mix, ramp, spot

GAP = 1.18          # what is left under a thing to duck under
LANE = 2.2
UP = Vector((0, 1, 0))


def cut_end(p, at, out, r, seed=0):
    """A sawn end: pale wood, its rings, set a finger into the bark."""
    out = Vector(out).normalized()
    side = (UP.cross(out)).normalized() if abs(out.y) < 0.9 else Vector((1, 0, 0))
    up = out.cross(side).normalized()
    n = 14
    ring = lambda k, h: [tuple(Vector(at) + out * h + (side * math.cos(2 * math.pi * j / n) + up * math.sin(2 * math.pi * j / n)) * r * k) for j in range(n)]
    tones = ("#8A5B3A", "#F3D3A0", "#DDAE70", "#F3D3A0", "#D9A666", "#EFC992")
    rows = [ring(0.96, -0.05), ring(0.93, 0.012), ring(0.74, 0.016), ring(0.52, 0.016), ring(0.30, 0.016), [tuple(Vector(at) + out * 0.016)]]
    f = p.rows(rows, paint=lambda q, m, i, j: vk.rgb(tones[i]), out=lambda m: vk.U(out))
    p.sharpen(f, 0.9)


def moss(p, at, r, seed, tag=None):
    """A cushion of moss sunk into what it grows on."""
    puff(p, at, r, lambda q, n, i, j: ramp("leaf", 0.52 + 0.34 * max(0.0, n.y) + 0.12 * spot(q, 2.0, seed)), seed, 9, 5, 0.05, 0.5)


def log():
    """Jump, one lane: a log across it, a stump of a branch so that it doesn't read as a pipe."""
    p = Cage("Log")
    xs = (-0.95, -0.90, -0.45, 0.10, 0.55, 0.90, 0.95)
    p.tube([(x, 0.285 + 0.012 * math.sin(x * 5), 0.02 * math.sin(x * 3)) for x in xs], [0.27, 0.300, 0.292, 0.300, 0.290, 0.302, 0.272], around=14, groove=0.06, paint=bark("bark", -0.05, 0.66, 3, 0.22))
    for s in (-1, 1):
        cut_end(p, (s * 0.95, 0.285, 0.02 * math.sin(s * 2.8)), (s, 0, 0), 0.240)
    b = [(0.35, 0.42, -0.06), (0.41, 0.60, -0.10), (0.44, 0.68, -0.115)]
    p.tube(b, [0.085, 0.074, 0.070], around=8, paint=bark("bark", -0.1, 0.8, 5, 0.0))
    cut_end(p, b[-1], Vector(b[-1]) - Vector(b[-2]), 0.066)
    moss(p, (-0.42, 0.545, 0.02), (0.26, 0.075, 0.17), 4)
    moss(p, (0.02, 0.555, 0.10), (0.15, 0.055, 0.12), 6)
    moss(p, (0.78, 0.55, 0.03), (0.13, 0.055, 0.13), 7)
    toadstool(p, (-0.66, 0.30, -0.26), 0.17, 0.105, (-0.02, -0.07))
    toadstool(p, (-0.50, 0.24, -0.28), 0.10, 0.070, (0.02, -0.05))
    return p.finish(1)


def trunk():
    """Jump, all lanes: a whole tree has come down, its roots out on the left."""
    p = Cage("Trunk")
    xs = (-4.9, -4.55, -3.9, -3.2, -2.4, -1.6, -0.8, 0.0, 0.8, 1.6, 2.4, 3.2, 4.2, 4.28)
    r = [0.52, 0.42, 0.335, 0.318, 0.310, 0.312, 0.304, 0.306, 0.300, 0.298, 0.294, 0.290, 0.282, 0.262]
    p.tube([(x, 0.30 + 0.015 * math.sin(x * 2.1), 0.06 * math.sin(x * 0.9)) for x in xs], r, around=14, groove=0.06, paint=bark("bark", -0.05, 0.68, 8, 0.22))
    cut_end(p, (4.28, 0.30 + 0.015 * math.sin(9.0), 0.06 * math.sin(3.85)), (1, 0, 0), 0.236)
    for a, l, w in ((25, 0.85, 0.15), (80, 1.05, 0.17), (140, 0.8, 0.15), (200, 0.55, 0.13), (330, 0.6, 0.13)):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.tube([(-4.62, 0.34 + s * 0.20, c * 0.20), (-4.98, 0.34 + s * (0.24 + l * 0.45), c * (0.24 + l * 0.45)), (-5.18, 0.36 + s * (0.24 + l * 0.85), c * (0.24 + l * 0.85))], [w, w * 0.8, w * 0.30], around=7, paint=bark("bark", -0.6, 1.7, a, 0.05))
    for x, z in ((-1.9, 0.05), (2.35, -0.04)):
        b = [(x, 0.46, z - 0.02), (x + 0.07, 0.64, z - 0.05), (x + 0.10, 0.70, z - 0.06)]
        p.tube(b, [0.088, 0.076, 0.072], around=8, paint=bark("bark", -0.1, 0.8, x, 0.0))
        cut_end(p, b[-1], Vector(b[-1]) - Vector(b[-2]), 0.068)
    for i, (x, w) in enumerate(((-3.35, 0.34), (-2.55, 0.18), (-0.95, 0.30), (-0.55, 0.16), (0.75, 0.22), (1.55, 0.34), (3.05, 0.26), (3.75, 0.18))):
        moss(p, (x, 0.30 + 0.015 * math.sin(x * 2.1) + 0.270, 0.06 * math.sin(x * 0.9) + 0.03), (w, 0.070, 0.16), i)
    for x, h, c in ((-2.95, 0.18, 0.115), (-2.76, 0.12, 0.080), (1.05, 0.16, 0.105), (1.22, 0.10, 0.070), (2.72, 0.15, 0.095)):
        toadstool(p, (x, 0.28, 0.06 * math.sin(x * 0.9) - 0.27), h, c, (0.01, -0.06))
    return p.finish(1)


def slab(p, rows, seed, moss_from=0.72, much=0.35):
    """A stone: a box with rounded edges through rows of (y, x0, x1, z0, z1)."""
    out = []
    for y, x0, x1, z0, z1 in rows:
        cx, cz, w, d = (x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0) / 2, (z1 - z0) / 2
        out.append([(cx + a * w, y, cz + b * d) for a, b in ((1, -0.6), (1, 0.6), (0.72, 1), (0, 1.06), (-0.72, 1), (-1, 0.6), (-1, -0.6), (-0.72, -1), (0, -1.06), (0.72, -1))])
    y0, y1 = rows[0][0], rows[-1][0]

    def rule(q, n, i, j):
        c = ramp("rock", 0.20 + 0.34 * (q.y - y0) / (y1 - y0) + 0.34 * max(0.0, n.y) + 0.20 * spot(q, 1.3, seed))
        return mix(c, ramp("leaf", 0.74 + 0.16 * spot(q, 2.2, seed)), vk.ease((n.y - moss_from + 0.25 * spot(q, 1.6, seed + 4)) / 0.2))
    f = p.rows(out, paint=rule)
    p.sharpen(f, much)
    return f


def dolmen():
    """Duck, one lane: two standing stones and one across. The stones sit in each other: nothing floats, no light between."""
    p = Cage("Dolmen")
    for s, lean in ((-1, 0.03), (1, -0.02)):
        x = s * 0.90
        slab(p, [(-0.12, x - 0.215, x + 0.215, -0.31, 0.31), (0.10, x - 0.210, x + 0.210, -0.30, 0.30), (0.45, x - 0.195 + lean / 2, x + 0.195 + lean / 2, -0.285, 0.285), (0.85, x - 0.182 + lean, x + 0.182 + lean, -0.265, 0.265), (GAP + 0.14, x - 0.165 + lean, x + 0.165 + lean, -0.25, 0.25)], 3 + s, 2.0)
        grass(p, (x + s * 0.10, 0.0, -0.33), 6, (0.16, 0.30), 0.22, 20 + s, 0.4)
    slab(p, [(GAP, -1.12, 1.10, -0.32, 0.32), (GAP + 0.07, -1.20, 1.18, -0.38, 0.38), (GAP + 0.24, -1.21, 1.21, -0.39, 0.39), (GAP + 0.40, -1.17, 1.20, -0.37, 0.38), (GAP + 0.52, -1.02, 1.04, -0.27, 0.28)], 9, 0.45)
    # a vine over its front edge, ending above the gap
    for x, l in ((-0.98, 0.30), (-0.80, 0.22), (0.86, 0.26)):
        pts = [(x, GAP + 0.50, -0.24), (x + 0.02, GAP + 0.42, -0.375), (x + 0.03, GAP + 0.40 - l * 0.6, -0.390), (x + 0.01, GAP + 0.42 - l, -0.385)]
        p.tube(pts, [0.022, 0.024, 0.020, 0.012], around=5, paint=lambda q, n, i, j: ramp("fern", 0.35))
        for k in range(3):
            c = Vector(pts[1]).lerp(Vector(pts[3]), k / 2.4)
            p.egg(tuple(c + Vector((0.055 * (-1) ** k, -0.01, -0.02))), (0.062, 0.040, 0.022), turn=Matrix.Rotation(math.radians(30 * (-1) ** k), 3, "Z"), around=6, along=4, paint=lambda q, n, i, j: ramp("leaf", 0.72))
    return p.finish(1)


def eye(p, at, out, r, name="Beast"):
    """A friendly eye: white, a big dark pupil, a glint. Each part is set into the one behind it."""
    out = Vector(out).normalized()
    x = UP.cross(out).normalized()
    m = Matrix((x, out.cross(x), out)).transposed()
    at = Vector(at)
    p.egg(tuple(at), (r, r * 1.16, r * 0.62), name + " Eye White", turn=m, around=12, along=8)
    p.egg(tuple(at + out * r * 0.40 + m @ Vector((0, -r * 0.05, 0))), (r * 0.66, r * 0.80, r * 0.34), name + " Eye", turn=m, around=10, along=6)
    p.egg(tuple(at + out * r * 0.69 + m @ Vector((-r * 0.20, r * 0.30, 0))), (r * 0.20, r * 0.24, r * 0.09), "Dino Glint", turn=m, around=6, along=4)


def longneck():
    """Duck, all lanes: a friendly long-neck stands beside the path and has put his neck across it to look who's coming."""
    p = Cage("LongNeck")
    y = GAP + 0.30
    pts = [(-15.2, 0.75, 1.9), (-14.0, 0.80, 1.7), (-12.8, 1.15, 1.25), (-11.6, 1.60, 0.8), (-10.3, 1.92, 0.45), (-8.9, 2.00, 0.2), (-7.7, 1.92, 0.05), (-6.7, 1.78, 0.0), (-5.8, 1.66, 0.0), (-4.7, y + 0.06, 0.0), (-3.8, y + 0.01, 0.0), (-2.9, y, 0.0), (-2.0, y, 0.0), (-1.1, y, 0.0), (-0.2, y, 0.0), (0.7, y, 0.0), (1.6, y, -0.01), (2.5, y + 0.02, -0.04), (3.2, y + 0.06, -0.07), (3.95, y + 0.14, -0.22)]
    r = [0.06, 0.17, 0.36, 0.68, 1.05, 1.22, 1.10, 0.78, 0.52, 0.385, 0.340, 0.318, 0.303, 0.296, 0.291, 0.288, 0.285, 0.286, 0.290, 0.27]

    def skin(q, n, i, j):
        c = ramp("blue", 0.5 + 0.5 * n.y)
        # darker bands over his back, soft like brush strokes; a pale throat
        k = vk.ease((n.y + 0.05) / 0.55) * vk.ease((math.sin(q.x * 2.1 + 0.5) + 0.15) / 0.8)
        return mix(c, "#4F8FDC", 0.72 * k)
    p.tube(pts, r, around=14, paint=skin)
    H = [(3.72, y + 0.12, -0.05, 0.16), (3.92, y + 0.20, -0.22, 0.34), (4.10, y + 0.25, -0.50, 0.42), (4.16, y + 0.20, -0.80, 0.37), (4.16, y + 0.12, -1.08, 0.31), (4.15, y + 0.10, -1.30, 0.25), (4.15, y + 0.10, -1.40, 0.13)]
    p.tube([h[:3] for h in H], [h[3] for h in H], around=14, squash=[1, 0.95, 0.92, 0.84, 0.74, 0.70, 0.70], paint=lambda q, n, i, j: ramp("blue", 0.5 + 0.5 * n.y - 0.18 * max(0, i - 3) / 3))
    for s in (-1, 1):
        eye(p, (4.155 + s * 0.215, y + 0.395, -0.80), (s * 0.30, 0.16, -0.94), 0.105)
        p.egg((4.15 + s * 0.09, y + 0.24, -1.335), (0.022, 0.017, 0.022), "Beast Line", around=6, along=4)
        p.egg((4.15 + s * 0.262, y + 0.13, -1.03), (0.030, 0.050, 0.070), "Beast Blush", around=8, along=5)
        for x, z in ((-10.4, 0.45), (-7.9, 0.1)):
            zz = z + s * 0.62
            p.tube([(x, 1.55, zz * 0.9), (x, 1.05, zz), (x, 0.55, zz), (x, 0.12, zz), (x, -0.10, zz)], [0.44, 0.43, 0.36, 0.37, 0.36], around=12, paint=lambda q, n, i, j: ramp("blue", 0.70 + 0.30 * n.z - 0.10 * (i == 3)))
            for t in (-1, 0, 1):
                p.egg((x + t * 0.17, 0.085, zz - 0.32 + abs(t) * 0.05), (0.080, 0.088, 0.075), "Horn", around=7, along=5)
    m = []
    for i in range(9):
        a = math.radians(-80 + 160 * i / 8)
        m.append((4.155 + math.sin(a) * 0.262, y + 0.005 + 0.055 * abs(math.sin(a)) ** 2, -1.13 - math.cos(a) * 0.262))
    p.tube(m, [0.008] + [0.015] * 7 + [0.008], "Beast Line", around=5)
    return p.finish(1)


def boulder():
    """Round, one lane: too high to jump, and it fills the lane."""
    p = Cage("Boulder")
    stone(p, (0, 0.86, 0.05), (0.98, 1.04, 0.88), 12, 0.60, 13, 9, 0.12)
    stone(p, (-0.78, 0.24, -0.66), (0.35, 0.33, 0.32), 9, 0.72, 9, 6, 0.10)
    stone(p, (0.84, 0.17, -0.58), (0.25, 0.23, 0.25), 11, 1.5, 9, 6, 0.10)
    toadstool(p, (-0.46, 0.0, -0.98), 0.20, 0.13, (-0.03, -0.01))
    grass(p, (0.40, 0.0, -0.92), 7, (0.18, 0.34), 0.26, 6, 0.4)
    grass(p, (-1.02, 0.0, -0.40), 6, (0.18, 0.34), 0.20, 9, 0.4)
    return p.finish(1)


def horned():
    """Round, one lane: a stout triceratops who isn't going to move. He faces the runner: frill, three horns, a beak."""
    p = Cage("Horned")
    skin = lambda q, n, i, j: mix(ramp("violet", 0.42 + 0.58 * n.y), "#D8CCFF", vk.ease((-n.y - 0.25) / 0.5))
    p.tube([(0, 0.50, 2.45), (0, 0.55, 2.20), (0, 0.72, 1.85), (0, 0.92, 1.45), (0, 1.00, 1.00), (0, 1.00, 0.50), (0, 0.98, 0.05), (0, 0.98, -0.25)], [0.05, 0.16, 0.36, 0.62, 0.78, 0.80, 0.68, 0.50], around=14, paint=skin)
    # the frill: a thick round plate leaning back, coral with a pale heart
    rows = []
    for k, (z, r) in enumerate(((-0.02, 0.50), (-0.10, 0.78), (-0.17, 0.95), (-0.27, 0.95), (-0.33, 0.74), (-0.31, 0.45))):
        row = []
        for j in range(18):
            u = 2 * math.pi * (j + 0.5) / 18
            x, yy = math.cos(u) * r * 1.02, math.sin(u) * r
            row.append((x, 1.10 + yy * (1.0 if yy > 0 else 0.72), z + yy * 0.20))
        rows.append(row)
    p.rows(rows, paint=lambda q, n, i, j: (vk.rgb("#8E7DEB"), vk.rgb("#9C6FD8"), vk.rgb("#F2694F"), vk.rgb("#FF7D5C"), mix("#FF9B72", "#FFC79A", 0.5), vk.rgb("#FFD9B0"))[i])
    for i in range(9):
        u = math.radians(2 + 176 * i / 8)
        p.egg((math.cos(u) * 0.95, 1.10 + math.sin(u) * 0.93, -0.22 + math.sin(u) * 0.18), (0.125, 0.125, 0.095), around=8, along=6, paint=lambda q, n, i, j: mix("#F4B98A", "#FFF1D6", 0.5 + 0.5 * n.y))
    face = lambda q, n, i, j: ramp("violet", 0.55 + 0.45 * n.y)
    p.tube([(0, 1.02, -0.18), (0, 1.02, -0.36), (0, 0.98, -0.62), (0, 0.88, -0.88), (0, 0.76, -1.12), (0, 0.68, -1.28), (0, 0.64, -1.36)], [0.30, 0.52, 0.54, 0.45, 0.33, 0.22, 0.10], around=14, paint=face)
    horn = lambda q, n, i, j: mix("#E3BE94", "#FFF6E2", min(1.0, i / 2.2))
    p.tube([(0, 0.76, -1.12), (0, 0.71, -1.28), (0, 0.61, -1.42), (0, 0.51, -1.47)], [0.27, 0.225, 0.14, 0.05], around=12, paint=horn)
    for s in (-1, 1):
        p.tube([(s * 0.26, 1.34, -0.55), (s * 0.31, 1.52, -0.74), (s * 0.35, 1.66, -0.96), (s * 0.37, 1.76, -1.18)], [0.120, 0.100, 0.068, 0.018], around=10, paint=horn)
        eye(p, (s * 0.385, 1.10, -0.80), (s * 0.62, 0.10, -0.78), 0.115)
        p.egg((s * 0.355, 0.88, -1.00), (0.035, 0.055, 0.070), "Beast Blush", around=8, along=5)
        p.egg((s * 0.075, 0.86, -1.31), (0.022, 0.018, 0.020), "Beast Line", around=6, along=4)
        for z in (0.10, 1.30):
            p.tube([(s * 0.50, 0.75, z), (s * 0.54, 0.45, z), (s * 0.54, 0.12, z), (s * 0.54, -0.08, z)], [0.30, 0.27, 0.27, 0.27], around=12, paint=lambda q, n, i, j: ramp("violet", 0.42 + 0.16 * i / 3 - 0.24 * n.z))
            for t in (-1, 0, 1):
                p.egg((s * 0.54 + t * 0.13, 0.065, z - 0.24 + abs(t) * 0.04), (0.060, 0.068, 0.062), "Horn", around=7, along=5)
    p.tube([(0, 0.98, -1.06), (0, 1.12, -1.16), (0, 1.24, -1.24)], [0.100, 0.074, 0.016], around=10, paint=horn)
    return p.finish(1)


def egg_body(p, at, k, seed=0, turn=None):
    """A cream egg with teal and coral spots, the only thing of its colours in the valley. Its spots lie on the shell."""
    m = turn or Matrix.Identity(3)
    at = Vector(at)
    from mathutils.bvhtree import BVHTree
    prof = lambda y: (0.235 - 0.045 * y)
    n, along = 18, 12
    shell = []
    for i in range(along + 1):
        v = math.pi * i / along
        y = -math.cos(v)
        r = math.sin(v) * prof(y)
        shell.append([Vector((math.cos(2 * math.pi * j / n) * r, y * 0.30, math.sin(2 * math.pi * j / n) * r)) for j in range(1 if i in (0, along) else n)])
    out = lambda q: tuple(at + m @ q * k)
    p.rows([[out(q) for q in r] for r in shell], paint=lambda q, nn, i, j: mix("#E9CFAE", "#FFFAEE", 0.25 + 0.75 * i / (along - 2)))
    flat, at_, faces = [q for r in shell for q in r], [], []
    o = 0
    for r in shell:
        at_.append(o)
        o += len(r)
    for i in range(along):
        a, b = shell[i], shell[i + 1]
        for j in range(n):
            q = [at_[i] + j % len(a), at_[i] + (j + 1) % len(a), at_[i + 1] + (j + 1) % len(b), at_[i + 1] + j % len(b)]
            faces.append(list(dict.fromkeys(q)))
    tree = BVHTree.FromPolygons(flat, faces)
    for q, (a, y, s) in enumerate(((20, 0.10, 0.070), (110, -0.05, 0.078), (200, 0.11, 0.066), (285, -0.04, 0.074), (65, -0.16, 0.050), (240, -0.17, 0.052), (150, 0.21, 0.044), (330, 0.19, 0.046), (160, -0.13, 0.036), (15, -0.10, 0.034))):
        a += seed * 47
        c, z = math.cos(math.radians(a)), math.sin(math.radians(a))
        f = math.sqrt(max(0.01, 1 - (y / 0.30) ** 2)) * prof(y / 0.30)
        e = Vector((c, y * 0.60, z)).normalized()
        x = UP.cross(e).normalized()
        t = Matrix((x, e.cross(x), e)).transposed()

        def on(u, w, h):
            """A point of the spot, laid on the shell as it really is (found by looking for it)."""
            q = Vector((c * f, y, z * f)) + t @ Vector((math.cos(u) * s * w, math.sin(u) * s * w, 0.12))
            hit = tree.ray_cast(q, -e)[0]
            return out((hit if hit is not None else q - e * 0.12) + e * h)
        ring = [[on(2 * math.pi * j / 12, w, h) for j in range(12)] for w, h in ((1.0, -0.006), (1.0, 0.0045), (0.55, 0.0050))] + [[on(0, 0, 0.0050)]]
        p.rows(ring, "Egg Teal" if q % 2 == 0 else "Egg Coral", cap0=False, out=lambda mm, e=e: vk.U(m @ e))


def egg():
    p = Cage("Egg")
    egg_body(p, (0, 0, 0), 1.0)
    return p.finish(0)


def gate():
    """Your best run so far, standing in the valley: two posts and a line of flags to run through."""
    p = Cage("Gate")
    for s in (-1, 1):
        x = s * 3.95
        p.tube([(x, -0.2, 0), (x, 0.3, 0), (x, 1.4, 0), (x, 2.6, 0), (x, 3.7, 0), (x, 4.2, 0)], [0.20, 0.175, 0.155, 0.145, 0.135, 0.125], around=10, groove=0.07, paint=bark("bark", -0.8, 4.4, 4, 0.18))
        p.egg((x, 4.36, 0), (0.24, 0.24, 0.24), "Flag Sun", around=12, along=8)
        stone(p, (x + s * 0.05, 0.10, 0.02), (0.44, 0.26, 0.40), 3 + s, 0.7, 11, 7, 0.10)
        # the rope is wound round the post, so it's clear what holds it
        for k in range(2):
            p.tube([(x + math.cos(2 * math.pi * j / 10) * 0.155, 4.02 + 0.055 * k, math.sin(2 * math.pi * j / 10) * 0.155) for j in range(11)], 0.028, "Rope", around=5)
    n = 10
    rope = [(-3.90 + 7.8 * i / n, 4.05 - 0.55 * (1 - (2 * i / n - 1) ** 2), 0) for i in range(n + 1)]
    p.tube(rope, 0.028, "Rope", around=5)
    for i in range(n):
        a, b = Vector(rope[i]), Vector(rope[i + 1])
        m = (a + b) / 2
        d = (b - a) * 0.40
        rows = [[tuple(m - d + Vector((0, 0, z))), tuple(m + d + Vector((0, 0, z))), tuple(m + Vector((0, -0.58, z)))] for z in (-0.02, 0.02)]
        f = p.rows(rows, ("Flag Coral", "Flag Sun", "Flag Sky")[i % 3], sway=lambda q, nn, i, j: 0.5 if j == 2 else 0.0)
        p.sharpen(f, 1.0)
    return p.finish(0)


def nest():
    """A nest of eggs beside the path: whose eggs Dino is bringing home."""
    import random
    p = Cage("Nest")
    p.rows([[(math.cos(2 * math.pi * j / 14) * 1.02, -0.10, math.sin(2 * math.pi * j / 14) * 1.02) for j in range(14)], [(math.cos(2 * math.pi * j / 14) * 0.95, 0.16, math.sin(2 * math.pi * j / 14) * 0.95) for j in range(14)], [(0, 0.18, 0)]],
           paint=lambda q, n, i, j: ramp("bark", 0.10 + 0.22 * i), cap0=False)
    rnd = random.Random(5)
    for layer, (n, r, y) in enumerate(((10, 1.02, 0.10), (10, 0.94, 0.28), (9, 1.03, 0.43))):
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * layer) / n
            h = 0.50 + rnd.uniform(-0.05, 0.08)
            t = Vector((-math.sin(a), rnd.uniform(-0.12, 0.12), math.cos(a)))
            c = Vector((math.cos(a) * r, y, math.sin(a) * r))
            tone = (0.62, 0.92, 0.42)[(i + layer) % 3]
            p.tube([tuple(c - t * h), tuple(c), tuple(c + t * h)], [0.085, 0.115, 0.080], around=7, paint=lambda q, nn, i, j, tone=tone: ramp("bark", tone + 0.16 * nn.y))
    for q, (x, z, t) in enumerate(((-0.33, -0.16, 14), (0.34, -0.22, -16), (0.02, 0.38, 6))):
        egg_body(p, (x, 0.50, z), 1.30, q, Matrix.Rotation(math.radians(t), 3, "Z"))
    for a in (200, 250, 320):
        o = way(a) * 1.18
        feather(p, (o.x, -0.05, o.z), way(a), 0.75, 0.15, 1.1, 0.95, "fern", 5)
    return p.finish(0)


OBSTACLES = {"Log": log, "Trunk": trunk, "Dolmen": dolmen, "LongNeck": longneck, "Boulder": boulder, "Horned": horned, "Egg": egg, "Gate": gate}
