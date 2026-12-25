"""Look 1: a long hall where one learns to use a sword. Morning sun through tall windows, a strip of canvas down the middle, swords on the wall."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pk
from pk import Piece, TAU, Vector, lerp, mat

L, R, BACK, FRONT, EAVES, RIDGE = -3.3, 3.3, 7.6, -7.0, 3.7, 5.0
WIN = [(-3.2, 0.72), (0.0, 0.72), (3.2, 0.72), (6.2, 0.62)]      # the windows' middles along the left wall, half their width
SILL, SPRING = 1.12, 2.62


def arch(c, h, n=18, sill=SILL, spring=SPRING):
    """An arched opening's outline (along the wall, z), from the sill's left corner round over the top."""
    pts = [(c - h, sill), (c - h, spring)]
    pts += [(c - h * math.cos(math.pi * i / n), spring + h * math.sin(math.pi * i / n)) for i in range(1, n)]
    return pts + [(c + h, spring), (c + h, sill)]


def left_wall(b, plaster, cream, glass):
    """The wall with its windows cut out: between them plain, round each a fan from the arch to a frame."""
    x = L
    edges = [FRONT] + [e for c, h in WIN for e in (c - h - 0.28, c + h + 0.28)] + [BACK]
    q = lambda a, c, z0, z1, m: b.quads([[(x, a, z0), (x, c, z0)], [(x, a, z1), (x, c, z1)]], m)
    for i in range(0, len(edges), 2):
        q(edges[i], edges[i + 1], 0, RIDGE, plaster)
    for c, h in WIN:
        a, d = c - h - 0.28, c + h + 0.28
        q(a, d, 0, SILL, plaster)
        o = arch(c, h)
        n = len(o)
        inner = [(x, p, z) for p, z in o]
        top = SPRING + h + 0.35
        outer = []
        for i, (p, z) in enumerate(o):
            if i == 0: outer.append((x, a, SILL))
            elif i == n - 1: outer.append((x, d, SILL))
            elif i == 1: outer.append((x, a, SPRING))
            elif i == n - 2: outer.append((x, d, SPRING))
            else:
                u, w = p - c, z - SPRING
                k = min((h + 0.28) / max(1e-6, abs(u)), (h + 0.35) / max(1e-6, w))
                outer.append((x, c + u * k, SPRING + w * k))
        b.quads([inner, outer], plaster)
        q(a, d, top, RIDGE, plaster)
        # the wall's thickness, a frame, bars
        deep = x - 0.30
        b.quads([inner, [(deep, p[1], p[2]) for p in inner]], cream, flip=True)
        b.quads([[(x + 0.03, c - h - 0.03, SILL), (x + 0.03, c + h + 0.03, SILL)], [(deep, c - h, SILL), (deep, c + h, SILL)]], cream)
        b.box(x - 0.02, x + 0.11, c - h - 0.12, c + h + 0.12, SILL - 0.07, SILL + 0.005, cream, 0.02)
        rim = arch(c, h + 0.055, sill=SILL)
        b.tube([(x + 0.02, p, z) for p, z in rim], 0.05, cream, 8, up=(1, 0, 0), squash=0.6)
        b.tube([(deep + 0.05, p, z) for p, z in arch(c, h - 0.03)], 0.035, cream, 8, up=(1, 0, 0))
        for d_ in (-h / 3, h / 3):
            b.tube([(deep + 0.05, c + d_, SILL), (deep + 0.05, c + d_, SPRING + math.sqrt(h * h - d_ * d_))], 0.016, cream, 6)
        for z in (1.62, 2.12, SPRING):
            b.tube([(deep + 0.05, c - h, z), (deep + 0.05, c + h, z)], 0.016, cream, 6)


def panel(b, wall, a, c, z0, z1, m, deep):
    """Boards with a sunk middle, on the right or the back wall."""
    if wall == "right":
        b.box(R - 0.06, R + 0.05, a, c, 0, z1 + 0.02, m, 0.004)
    else:
        b.box(a, c, BACK - 0.06, BACK + 0.05, 0, z1 + 0.02, m, 0.004)


def wainscot(b, green, dark):
    """The lower wall, panelled, with a rail on it; on every wall."""
    H = 1.0
    for wall in ("left", "right", "back"):
        a0, a1 = (FRONT, BACK) if wall != "back" else (L, R)

        def bx(a, c, o0, o1, z0, z1, m, r=0.008):
            if wall == "right": b.box(R - o1, R - o0, a, c, z0, z1, m, r)
            elif wall == "left": b.box(L + o0, L + o1, a, c, z0, z1, m, r)
            else: b.box(a, c, BACK - o1, BACK - o0, z0, z1, m, r)
        bx(a0, a1, -0.02, 0.035, 0.0, H, green)
        bx(a0, a1, 0.0, 0.075, 0.0, 0.15, dark, 0.012)
        bx(a0, a1, 0.0, 0.085, H - 0.03, H + 0.025, dark, 0.016)
        n = int((a1 - a0) / 0.82)
        w = (a1 - a0) / n
        for i in range(n):
            s, e = a0 + i * w + 0.10, a0 + (i + 1) * w - 0.10
            for x0, x1, z0, z1 in ((s, e, 0.24, 0.27), (s, e, 0.84, 0.87), (s, s + 0.03, 0.24, 0.87), (e - 0.03, e, 0.24, 0.87)):
                bx(x0, x1, 0.03, 0.055, z0, z1, green, 0.008)


def rack(b, at, wood, brass, colours, wall="back"):
    """Practice swords standing in a rack on the wall."""
    x0, z0 = at
    w = 0.17 * len(colours) + 0.10
    put = (lambda a, o, z: (a, BACK - o, z)) if wall == "back" else (lambda a, o, z: (R - o, a, z))
    bx = (lambda a, c, o0, o1, z0, z1, m, r: b.box(a, c, BACK - o1, BACK - o0, z0, z1, m, r)) if wall == "back" else (lambda a, c, o0, o1, z0, z1, m, r: b.box(R - o1, R - o0, a, c, z0, z1, m, r))
    for z in (z0, z0 + 0.62):
        bx(x0, x0 + w, 0.0, 0.13, z, z + 0.055, wood, 0.012)
    for i, c in enumerate(colours):
        a = x0 + 0.05 + 0.17 * (i + 0.5)
        m = mat("Blade " + c, c, rough=0.4, spec=0.4, wander=0.04, coat=0.25)
        P = lambda z: put(a, 0.085, z)
        b.tube([P(z0 - 0.17), P(z0 + 0.60), P(z0 + 0.88), P(z0 + 0.95)], [0.030, 0.030, 0.026, 0.006], m, 10, squash=0.5, up=(0, 1, 0) if wall == "back" else (1, 0, 0))
        b.tube([P(z0 - 0.17 - 0.03), P(z0 - 0.17)], 0.0, brass, 6)
        q = put(a, 0.085, z0 - 0.185)
        b.box(q[0] - (0.075 if wall == "back" else 0.02), q[0] + (0.075 if wall == "back" else 0.02), q[1] - (0.02 if wall == "back" else 0.075), q[1] + (0.02 if wall == "back" else 0.075), q[2] - 0.018, q[2] + 0.018, brass, 0.012)
        b.tube([P(z0 - 0.20), P(z0 - 0.37)], 0.018, mat("Grip", "#5B3F2E", rough=0.8), 10)
        b.ball(P(z0 - 0.385), 0.027, brass, 2)


def tree(b, at, r, m, trunk, seed):
    b.tube([(at[0], at[1], -3), (at[0] + 0.1, at[1], at[2])], 0.16, trunk, 8)
    import random
    rnd = random.Random(seed)
    for i in range(9):
        a, e = rnd.random() * TAU, rnd.random()
        b.ball((at[0] + math.cos(a) * r * 0.62, at[1] + math.sin(a) * r * 0.75, at[2] + r * (0.9 * e - 0.1)), r * rnd.uniform(0.42, 0.62), m, 3, rough=0.12, seed=i + seed)


def build():
    plaster = mat("Plaster", "#F4E6CB", rough=0.95, spec=0.1, wander=0.045, size=2.2)
    cream = mat("Cream paint", "#FBF3E2", rough=0.55, wander=0.02)
    green = mat("Sage paint", "#8FB09C", rough=0.6, wander=0.06, size=1.2)
    dark = mat("Sage paint, dark", "#7A9C88", rough=0.55, wander=0.05)
    beam = mat("Beam", "#A87B57", rough=0.7, wander=0.13, size=0.7)
    wood = mat("Oak", "#C08A5A", rough=0.5, wander=0.12, size=0.5, coat=0.1)
    brass = mat("Brass", "#D8A24A", rough=0.32, metal=1.0, wander=0.03)
    floor = pk.boards("Floor", "#E2B98C", "#D4A678", "#A97C54", long=2.1, wide=0.155, rough=0.36, spec=0.4, grain=0.07, gap_size=0.004)
    canvas = mat("Canvas", "#4C8C95", rough=0.95, spec=0.1, wander=0.055, size=0.8, bump=0.25, bump_size=0.02)
    line = mat("Line", "#F6EBD2", rough=0.9, wander=0.03)
    leather = mat("Leather", "#A65F3B", rough=0.5, wander=0.14, size=0.3, coat=0.2)
    leaf = mat("Leaf", "#5E9B52", rough=0.6, wander=0.2, size=0.3, through=0.15)
    pot = mat("Pot", "#D9774F", rough=0.7, wander=0.07)
    white = mat("White cloth", "#F7F2E8", rough=0.95, wander=0.03, sheen=0.3)
    red = mat("Banner red", "#CF5A4C", rough=0.95, wander=0.07, sheen=0.3)

    b = Piece("Hall")
    b.quads([[(L - 0.5, FRONT, 0), (R + 0.5, FRONT, 0)], [(L - 0.5, BACK, 0), (R + 0.5, BACK, 0)]], floor)
    left_wall(b, plaster, cream, None)
    b.quads([[(R, FRONT, 0), (R, BACK, 0)], [(R, FRONT, RIDGE), (R, BACK, RIDGE)]], plaster, flip=True)
    # the back wall: a round window high up
    n, ro, zc = 48, 0.80, 3.25
    ring = [(math.cos(TAU * i / n) * ro, BACK, zc + math.sin(TAU * i / n) * ro) for i in range(n)]

    def far(i):
        a = TAU * i / n
        k = min(4.0 / max(1e-6, abs(math.cos(a))), (2.2 if math.sin(a) > 0 else zc) / max(1e-6, abs(math.sin(a))))
        return (math.cos(a) * k, BACK, zc + math.sin(a) * k)
    b.quads([ring, [far(i) for i in range(n)]], plaster, around=True)
    b.quads([ring, [(p[0], BACK + 0.3, p[2]) for p in ring]], cream, around=True, flip=True)
    b.tube([(p[0] * 1.06, BACK - 0.02, zc + (p[2] - zc) * 1.06) for p in ring], 0.06, cream, 8, closed=True, up=(0, -1, 0), squash=0.7)
    for i in range(4):
        a = math.pi * i / 4 + math.pi / 8
        b.tube([(math.cos(a) * ro, BACK + 0.2, zc + math.sin(a) * ro), (-math.cos(a) * ro, BACK + 0.2, zc - math.sin(a) * ro)], 0.018, cream, 6)
    b.tube([(math.cos(TAU * i / 32) * 0.28, BACK + 0.2, zc + math.sin(TAU * i / 32) * 0.28) for i in range(32)], 0.02, cream, 6, closed=True, up=(0, -1, 0))
    wainscot(b, green, dark)
    # the roof: beams across, boards over them
    roof = mat("Roof boards", "#E4C79C", rough=0.85, wander=0.08, size=0.8)
    for s in (-1, 1):
        b.quads([[(s * 3.6, FRONT, EAVES), (s * 3.6, BACK, EAVES)], [(0, FRONT, RIDGE + 0.25), (0, BACK, RIDGE + 0.25)]], roof, flip=s > 0)
    for y in (-5.0, -1.6, 1.6, 4.75, 7.3):
        b.box(L - 0.1, R + 0.1, y - 0.09, y + 0.09, EAVES - 0.22, EAVES, beam, 0.02)
        for s in (-1, 1):
            b.tube([(s * 3.5, y, EAVES - 0.05), (0, y, RIDGE + 0.1)], 0.10, beam, 4, up=(0, 1, 0))
            b.tube([(s * 3.28, y, EAVES - 0.95), (s * 2.35, y, EAVES - 0.12)], 0.075, beam, 4, up=(0, 1, 0))
            b.box(s * 3.3 - 0.09, s * 3.3 + 0.09, y - 0.09, y + 0.09, 1.0, EAVES, beam, 0.02)
        b.box(-0.08, 0.08, y - 0.08, y + 0.08, EAVES, RIDGE + 0.1, beam, 0.02)
    # the strip: canvas with its lines
    b.box(-1.0, 1.0, -4.6, 6.3, 0.0, 0.022, canvas, 0.008)
    for y0, y1 in ((-4.42, -4.36), (6.06, 6.12), (0.96, 1.0)):
        b.box(-0.92, 0.92, y0, y1, 0.0, 0.0235, line, 0.0)
    for s in (-1, 1):
        b.box(s * 0.92 - 0.02, s * 0.92 + 0.02, -4.42, 6.12, 0.0, 0.0235, line, 0.0)
        for y in (-0.9, 2.86):
            b.box(-0.45, 0.45, y - 0.02, y + 0.02, 0.0, 0.0236, line, 0.0)
    # banners either side of the round window
    for s in (-1, 1):
        x = s * 1.72
        rows = []
        for j in range(13):
            z = 3.42 - 1.75 * j / 12
            rows.append([(x + (k / 10 - 0.5) * 0.74, BACK - 0.10 - 0.025 * math.sin(k * 0.9 + s) * (0.4 + j / 12), z - (0.13 * (1 - abs(k / 5 - 1)) if j == 12 else 0)) for k in range(11)])
        b.quads(rows, red if s < 0 else mat("Banner blue", "#4A78B4", rough=0.95, wander=0.07, sheen=0.3), flip=True)
        b.tube([(x - 0.43, BACK - 0.11, 3.43), (x + 0.43, BACK - 0.11, 3.43)], 0.022, brass, 10)
        for q in (-1, 1):       # two plain swords crossed
            c = Vector((x, BACK - 0.155, 2.62))
            d = Vector((q * 0.55, 0, 0.835))
            b.tube([c - d * 0.20, c + d * 0.30, c + d * 0.36], [0.022, 0.022, 0.003], line, 8, squash=0.3, up=(0, 1, 0))
            e = Vector((d.z, 0, -d.x))
            b.tube([c - d * 0.20 - e * 0.075, c - d * 0.20 + e * 0.075], 0.013, line, 8)
            b.tube([c - d * 0.20, c - d * 0.32], 0.012, line, 8)
    # swords on the back wall, both sides
    rack(b, (-2.72, 1.50), wood, brass, ["#D9533F", "#E9B23C", "#4E9A62", "#3B74C4"])
    rack(b, (1.92, 1.50), wood, brass, ["#3B74C4", "#D9533F", "#E9B23C", "#4E9A62"])
    # right: wall bars, a bench with a towel, a vaulting horse, a plant in the corner
    for y0 in (0.2, 1.35):
        for y in (y0, y0 + 1.0):
            b.box(R - 0.16, R - 0.02, y - 0.03, y + 0.03, 0.12, 2.75, wood, 0.012)
        for i in range(13):
            z = 0.42 + i * 0.185
            b.tube([(R - 0.12, y0, z), (R - 0.12, y0 + 1.0, z)], 0.018, mat("Bar", "#E2B889", rough=0.4, wander=0.05, coat=0.2), 8)
    by0, by1, bx = 3.1, 5.0, 2.62
    b.box(bx, bx + 0.40, by0, by1, 0.40, 0.45, wood, 0.014)
    for y in (by0 + 0.2, by1 - 0.2):
        for x in (bx + 0.05, bx + 0.35):
            b.box(x - 0.025, x + 0.025, y - 0.03, y + 0.03, 0, 0.41, wood, 0.008)
        b.box(bx + 0.05, bx + 0.35, y - 0.018, y + 0.018, 0.16, 0.20, wood, 0.006)
    rows = [[(bx + 0.42 - u * 0.44 if u >= 0 else bx + 0.42, by0 + 0.45 + v * 0.42, 0.462 if u < 0.98 else 0.46) for v in (0, 0.33, 0.66, 1)] for u in (0, 0.5, 0.97)]
    rows += [[(bx - 0.018 - 0.006 * math.sin(v * 9), by0 + 0.45 + v * 0.42, 0.44 - d) for v in (0, 0.33, 0.66, 1)] for d in (0.0, 0.09, 0.2)]
    b.quads(rows, white)
    # the horse
    hx, hy = 2.45, -0.95
    b.tube([(hx, hy - 0.62, 0.78), (hx, hy - 0.58, 0.80), (hx, hy + 0.58, 0.80), (hx, hy + 0.62, 0.78)], [0.12, 0.19, 0.19, 0.12], leather, 20)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.tube([(hx + sx * 0.10, hy + sy * 0.42, 0.68), (hx + sx * 0.24, hy + sy * 0.52, 0.0)], 0.032, wood, 10)
    # the plant
    q = Vector((-2.72, 6.75, 0))
    b.turned([(0.17, 0.0), (0.20, 0.05), (0.27, 0.38), (0.285, 0.40), (0.285, 0.46), (0.25, 0.46), (0.24, 0.40), (0.001, 0.40)], pot, q)
    import random
    rnd = random.Random(4)
    for i in range(17):
        a, up, ln = i * 2.4, rnd.uniform(0.35, 1.0), rnd.uniform(0.55, 0.95)
        d = Vector((math.cos(a), math.sin(a), 0))
        p0 = q + Vector((0, 0, 0.42))
        sp = [p0 + d * (ln * 0.75 * t * (1.15 - up * 0.5)) + Vector((0, 0, ln * (1.25 * up * t - 0.45 * t * t * (1.2 - up)))) for t in (0, 0.35, 0.7, 1.0)]
        side = Vector((-d.y, d.x, 0))
        w = [0.012, 0.075, 0.085, 0.004]
        b.quads([[p - side * k, p + Vector((0, 0, -0.015)), p + side * k] for p, k in zip(sp, w)], leaf)
        b.quads([[p + side * k, p + Vector((0, 0, -0.018)), p - side * k] for p, k in zip(sp, w)], leaf)
    # a lamp or two
    for y in (0.0, 3.2):
        b.tube([(0, y, RIDGE - 0.2), (0, y, 3.72)], 0.010, brass, 6)
        b.turned([(0.26, 0.0), (0.262, 0.012), (0.20, 0.10), (0.07, 0.19), (0.03, 0.24), (0.001, 0.24)], mat("Lamp", "#648672", rough=0.4, coat=0.3, wander=0.03), (0, y, 3.50))
        b.ball((0, y, 3.52), 0.085, mat("Bulb", "#FFF3D2", glow=1.6, wander=0), 2)
    b.finish(sharp=38)
    # outside: trees and light
    o = Piece("Outside")
    g1, g2 = mat("Tree", "#79B457", rough=0.9, wander=0.18, size=0.7), mat("Tree 2", "#A5C974", rough=0.9, wander=0.15, size=0.7)
    trunk = mat("Trunk", "#8A6B52", rough=0.9)
    tree(o, (-9.5, 3.2, 0.9), 1.9, g1, trunk, 3)
    tree(o, (-10.5, 8.6, 1.3), 2.2, g2, trunk, 5)
    tree(o, (-11.0, -1.4, 0.7), 2.0, g2, trunk, 9)
    tree(o, (-1.6, 14.0, 2.4), 1.6, g2, trunk, 12)
    o.finish(sharp=0)


def light():
    pk.world("#FFF6E4", "#CBE6FA", 1.6)
    pk.sun((-0.78, -0.30, 0.66), 11.0, "#FFDFA6", 1.0)
    for c, h in WIN:
        pk.area("Window", (L - 0.36, c, 2.2), 2.1, 13, "#F2F4FF", (0, c, 1.4), wide=1.35)
    pk.area("Round", (0, BACK + 0.25, 3.25), 1.3, 8, "#FFF6E6", (0, 2, 1.0))
    pk.area("Room", (0.8, -5.6, 3.0), 4.0, 190, "#FFF4E4", (0, 3, 1.0))


def fight(people=True):
    if not people:
        return
    # the moment before: you with the sword drawn back, the other with a guard across it
    pk.person("You", (0, 0, 0.022), 0, dict(torso=(8, 14, 0), head=(2, -12, 0), hand_r=(0.30, 1.02, 0.14), hand_l=(-0.20, 0.80, 0.24), blade=(0.55, 0.78, 0.05), edge=(-1, -0.3, 0.4), crouch=0.07, feet=((-0.14, 0.17), (0.15, -0.17))), team="#2F6FE4")
    a = math.radians(28)
    pk.person("Bora", (0, 2.0, 0.022), 180, dict(torso=(3, 0, 0), hand_r=(0.40 * math.cos(a), 0.90 - 0.40 * math.sin(a) + 0.02, 0.33), hand_l=(-0.40 * math.cos(a), 0.92 + 0.40 * math.sin(a), 0.33), blade=(-math.cos(a), math.sin(a), 0), edge=(math.sin(a), math.cos(a), 0), crouch=0.07,
                                                    feet=((-0.15, 0.12), (0.15, -0.12))), team="#E8413C")


EYE, LOOK, FOV = (0.86, -1.95, 1.66), (0.20, 1.2, 0.98), 48

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    pk.clear()
    build()
    light()
    fight("--empty" not in args)
    pk.camera(EYE, LOOK, FOV)
    if "--wide" in args:
        pk.camera((2.9, -6.2, 2.6), (-0.4, 2.5, 1.2), 55)
    part = float(args[args.index("--part") + 1]) if "--part" in args else 1.0
    n = int(args[args.index("--samples") + 1]) if "--samples" in args else 128
    pk.shoot(args[0], n, part, bounces=8, view="AgX", look="AgX - Punchy", exposure=1.05)
