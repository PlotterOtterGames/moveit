"""The tops. In the mirror they lie over whatever the player wears, so each one covers from the neck to the hips and the shoulders, with a little
room to spare. One idea a garment, ordinary sewing (a neckband, a cuff, a placket), folds where cloth folds."""
import math

from mathutils import Vector, noise

from kit import Piece, arm_point, clamp, curve, displace, down_the_side, drape, ease, lerp, material, relax, round_at, torso, wrinkle

TAU = 2 * math.pi


def front(a):
    """1 in the middle of the front, 0 at the sides and behind."""
    return max(0.0, -math.cos(a))


def bodice(b, mat, top=0.115, dip=0.05, back_dip=0.0, hem=-1.0, hem_front=0.0, room=None, nu=64, nv=44, cap0="in", cap1="in", out=None, square=2.3):
    """A body of cloth from the neck to the hem. room: how far from the body at a height, [(depth below the shoulders, room)]."""
    room = room or [(-0.2, 0.016), (0.0, 0.024), (0.3, 0.030), (0.62, 0.034), (0.9, 0.040), (1.2, 0.05)]

    def fn(u, v):
        a = TAU * u
        z0 = top - dip * front(a) ** 1.5 - back_dip * front(a + math.pi)
        z1 = hem - hem_front * front(a) ** 2
        z = down_the_side(z0, z1, v)
        r = curve(room, -z)
        p = round_at(z, a, r, r * 1.15, square=lerp(2.0, square, ease(0.12, 0.0, z)))
        return out(p, a, v, z) if out else p
    return b.grid(fn, nu, nv, mat, cap0=cap0, cap1=cap1)


def band(b, mat, at, width, thick=0.010, room=0.0, nu=56, height=None):
    """A band round the body (a waistband, a belt, a ribbing): at(a) -> height of its middle."""
    def fn(u, v):
        a = TAU * u
        t = v * 2 - 1
        z = at(a) - t * width / 2
        return round_at(z, a, room + thick * math.sqrt(max(0.0, 1 - abs(t) ** 6)))
    return b.grid(fn, nu, 6, mat, cap0="in", cap1="in")


def neck_ring(b, mat, top=0.115, dip=0.05, back_dip=0.0, r=0.014, room=0.018, flat=0.8, nu=48):
    path = []
    for i in range(nu):
        a = TAU * i / nu
        z = top - dip * front(a) ** 1.5 - back_dip * front(a + math.pi)
        path.append(round_at(z, a, room, square=2.0))
    b.tube(path, r, mat, 8, closed=True, squash=flat, up=(0, 0, 1))


def sleeve(b, mat, length, radius, start=-0.085, nu=32, nv=20, cap1="in", shape=None, both=True, tie="arm"):
    """The right sleeve round the resting arm, and its twin. radius: [(along the arm, radius)]; shape(place, a, s, v) moves a point."""
    b.tie = tie
    first = len(b.v)

    def fn(u, v):
        s = lerp(start, length, v ** 1.15)
        a = TAU * u
        r = curve(radius, s)
        p = arm_point(1, s, -math.sin(a) * r, -math.cos(a) * r)
        return shape(p, a, s, v) if shape else p
    b.grid(fn, nu, nv, mat, cap0="flat", cap1=cap1)
    return first


def cuff(b, mat, s, r, width=0.03, thick=0.010, nu=28):
    def fn(u, v):
        a = TAU * u
        t = v * 2 - 1
        q = r + thick * math.sqrt(max(0, 1 - abs(t) ** 6))
        return arm_point(1, s + t * width / 2, -math.sin(a) * q, -math.cos(a) * q)
    b.grid(fn, nu, 6, mat, cap0="in", cap1="in")


CAP = [(-0.085, 0.01), (-0.07, 0.060), (-0.02, 0.092), (0.05, 0.108)]


def satin():
    return material("Satin (chosen colour)", "#D4D4D4", tint=True, rough=0.46, spec=0.38, sheen=0.45, bump=("weave", 0.012, 0.10))


def cotton():
    return material("Cotton (chosen colour)", "#D4D4D4", tint=True, rough=0.85, sheen=0.2, bump=("weave", 0.010, 0.18))


def top_princess():
    """A satin bodice with a gathered neckline and short puffed sleeves."""
    s = satin()
    b = Piece("top_princess.body", "torso", "top")

    def out(p, a, v, z):
        # princess seams: a shallow line either side of the front and back, curving in to the waist
        side = abs(math.sin(a))
        seam = curve([(0.0, 0.62), (0.3, 0.60), (0.62, 0.44), (1.0, 0.56)], -z)
        k = math.exp(-((side - seam) / 0.035) ** 2) * ease(0.02, -0.12, z)
        c = Vector((0, torso(z)[2], z))
        p = p + (c - p).normalized() * 0.010 * k
        # gathers at the neck
        g = ease(-0.10, 0.10, z)
        return p + (p - c).normalized() * 0.006 * g * math.sin(a * 34)
    bodice(b, s, top=0.100, dip=0.060, back_dip=0.012, hem=-1.05, hem_front=0.045, out=out, nu=136, nv=40,
           room=[(-0.2, 0.012), (0.0, 0.02), (0.3, 0.030), (0.62, 0.022), (0.85, 0.036), (1.05, 0.052), (1.2, 0.07)])
    neck_ring(b, s, top=0.100, dip=0.060, back_dip=0.012, r=0.012, room=0.015)
    b.tie = "arm"
    first = len(b.v)

    def puff(p, a, s_, v):
        c = arm_point(1, s_)
        g = 0.006 * math.sin(a * 15 + 1.5 * math.sin(a * 3)) * (0.4 + 1.2 * (ease(0.55, 1, v) + ease(0.3, 0.0, v)))
        return p + (p - c).normalized() * g + Vector((0, 0, 0.012 * math.sin(math.pi * v)))
    sleeve(b, s, 0.27, [(-0.085, 0.01), (-0.07, 0.07), (-0.02, 0.130), (0.07, 0.165), (0.16, 0.166), (0.23, 0.135), (0.27, 0.100)], nu=96, nv=20, shape=puff, cap1=None)
    cuff(b, s, 0.275, 0.092, 0.034, 0.012)
    b.mirrored(first)
    ob = b.finish()
    wrinkle(ob, 0.16, 0.010, lambda p: ease(-0.35, -0.65, p.z) * ease(-1.10, -0.85, p.z), 1, (0.5, 0.5, 2.2))
    return ob



def petal(b, mat, a0, half, z0, z1, room, lift, nu=10, nv=14, tip=0.55, crease=0.006, cup=0.012):
    """One soft petal lying on the body: its middle at the angle a0, from the height z0 down to z1, lifting off as it goes."""
    def fn(u, v):
        x = u * 2 - 1
        v = 1 - (1 - v) ** 1.9                         # more rows toward the tip: it's round
        k = 1.0 if v < tip else max(0.0, 1 - ((v - tip) / (1 - tip)) ** 2.3) ** 0.5
        w = lerp(0.72, 1.0, ease(0, tip, v)) * max(k, 0.02)
        z = down_the_side(z0, z1, v)
        r = room + lift * v ** 1.6 + cup * (1 - x * x) * math.sin(math.pi * min(1, v * 1.1)) - crease * math.exp(-(x / 0.10) ** 2) * (1 - v * 0.6)
        return round_at(z, a0 + x * half * w, r)
    b.grid(fn, nu, nv, mat, closed=False)


def petal_ring(b, mat, n, z0, z1, room, lift, phase=0.0, full=1.25, wobble=0.02, **kw):
    for i in range(n):
        a = TAU * (i + phase) / n
        q = noise.noise(Vector((i * 3.7, n * 1.3, z0 * 9)))
        petal(b, mat, a, TAU / n / 2 * full, z0, z1 + wobble * q, room + 0.004 * (i % 2), lift * (1 + 0.25 * q), **kw)


def top_fairy():
    """A light blouse with a collar of two rows of petals, petals for sleeves."""
    c, s = cotton(), satin()
    b = Piece("top_fairy.body", "torso", "top")
    bodice(b, c, top=0.11, dip=0.05, hem=-1.08, room=[(-0.2, 0.012), (0.0, 0.018), (0.3, 0.026), (0.62, 0.022), (0.85, 0.036), (1.2, 0.06)], nu=72, nv=36)
    petal_ring(b, s, 9, -0.79, -1.20, 0.045, 0.05, 0.5, cup=0.016, full=1.55)
    petal_ring(b, s, 9, -0.79, -1.10, 0.058, 0.05, 0.0, cup=0.016, full=1.55)
    band(b, s, lambda a: -0.80, 0.05, 0.014, 0.046)
    # a short loose frill for a sleeve, in two layers
    first = len(b.v)
    for k, L in enumerate((0.30, 0.20)):
        def frill(p, a, s_, v, k=k):
            c = arm_point(1, s_)
            return p + (p - c).normalized() * (0.022 * v ** 1.5 * math.sin(a * 9 + k * 1.7 + 0.8 * math.sin(a * 2)))
        sleeve(b, s, L, [(-0.075, 0.01), (-0.06, 0.055), (-0.02, 0.090 + 0.012 * k), (0.06, 0.118 + 0.014 * k), (L, 0.175 + 0.008 * k)], nu=72, nv=12, cap1=None, shape=frill, tie="frill")
    b.mirrored(first)
    b.tie = "torso"
    petal_ring(b, s, 10, 0.10, -0.26, 0.026, 0.035, 0.5)
    petal_ring(b, s, 10, 0.115, -0.13, 0.040, 0.035, 0.0)
    neck_ring(b, s, top=0.12, dip=0.05, r=0.013, room=0.026)
    ob = b.finish()
    ob["both"] = 1
    return ob


def top_mermaid():
    """A fitted top of small scales, plain satin at the neck, the cuffs and the hem."""
    sc = material("Scales (chosen colour)", "#CFCFCF", tint=True, rough=0.30, spec=0.6, metal=0.15, bump=("scales", 0.050, 0.55))
    s = satin()
    b = Piece("top_mermaid.body", "torso", "top")
    room = [(-0.2, 0.012), (0.0, 0.016), (0.3, 0.022), (0.62, 0.016), (0.85, 0.026), (1.05, 0.036), (1.2, 0.05)]
    bodice(b, sc, top=0.085, dip=0.03, hem=-1.05, hem_front=0.03, room=room, nu=64, nv=40)
    band(b, s, lambda a: -1.05 - 0.03 * front(a) ** 2 + 0.012, 0.055, 0.012, 0.042)
    band(b, s, lambda a: 0.075 - 0.03 * front(a) ** 1.5, 0.045, 0.012, 0.014)
    b.tie = "arm"
    first = len(b.v)
    sleeve(b, sc, 0.24, CAP + [(0.24, 0.112)], nu=28, nv=14, cap1=None)
    cuff(b, s, 0.24, 0.108, 0.036, 0.011)
    b.mirrored(first)
    return b.finish()


def star(r, inner=0.5, n=5, round_=3):
    pts = [((r if i % 2 == 0 else r * inner) * math.sin(math.pi * i / n), (r if i % 2 == 0 else r * inner) * math.cos(math.pi * i / n)) for i in range(2 * n)]
    out = []
    for i in range(len(pts)):
        p, q, w = pts[i - 1], pts[i], pts[(i + 1) % len(pts)]
        for k in range(round_):
            t = (k + 0.5) / round_
            k0, k1 = 0.16 * (1 - t), 0.16 * t
            out.append((q[0] + (p[0] - q[0]) * k0 + (w[0] - q[0]) * k1, q[1] + (p[1] - q[1]) * k0 + (w[1] - q[1]) * k1))
    return out


def on_chest(b, pts, mat, at, room=0.045, thick=0.012):
    """A flat patch sewn on the front: pts (x, z) round it, lying on the body's own curve."""
    cx, cz = at
    c = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts))
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    pts = pts[::-1] if area > 0 else pts
    n = len(pts)

    def skin(x, z, out):
        w, d, y = torso(z)
        k = min(0.98, abs(x) / (w + room))
        return Vector((x, y - (d + room * 1.15) * (1 - k ** 2.3) ** (1 / 2.3) - out, z))

    def fn(u, v):
        p = pts[int(round(u * n)) % n]
        k = 1.0 if v < 0.3 else 1 - ((v - 0.3) / 0.7) * 0.98
        o = -0.012 if v < 0.01 else thick * min(1, 0.55 + 0.5 * (1 - k) * 3)
        return skin(cx + c[0] + (p[0] - c[0]) * k, cz + c[1] + (p[1] - c[1]) * k, o)
    b.grid(fn, n, 5, mat, cap1="flat")


def top_hero():
    """A long-sleeved suit: a white yoke over the shoulders, a star, plain cuffs."""
    j = material("Jersey (chosen colour)", "#D0D0D0", tint=True, rough=0.62, sheen=0.35)
    w = material("White jersey", "#F0EEEA", rough=0.65, sheen=0.3)
    y = material("Yellow felt", "#F7C23C", rough=0.7, sheen=0.3)
    b = Piece("top_hero.body", "torso", "top")
    bodice(b, j, top=0.10, dip=0.02, hem=-1.02, room=[(-0.2, 0.010), (0.0, 0.016), (0.3, 0.020), (0.62, 0.016), (0.85, 0.026), (1.2, 0.04)], nu=56, nv=38)

    def yoke(u, v):
        a = TAU * u
        low = -0.155 - 0.10 * front(a) ** 3 - 0.05 * front(a + math.pi) ** 3
        z = down_the_side(0.138, low, v)
        return round_at(z, a, curve([(-0.2, 0.018), (0.0, 0.024), (0.3, 0.028)], -z), square=lerp(2.0, 2.3, ease(0.12, 0, z)))
    b.grid(yoke, 56, 18, w, cap1="in")

    def collar(u, v):
        a = TAU * u
        z = lerp(0.215, 0.095, v) - 0.015 * front(a)
        wd = lerp(0.112, 0.135, v)
        return Vector((-math.sin(a) * wd, math.cos(a) * lerp(0.112, 0.118, v) + 0.01, z))
    b.grid(collar, 40, 6, j, cap0="in", cap1="in")
    on_chest(b, star(0.105), y, (0, -0.40), room=0.024, thick=0.014)
    b.tie = "arm"
    first = len(b.v)
    sleeve(b, w, 0.15, [(p[0], p[1] * 1.03) for p in CAP] + [(0.15, 0.115)], nu=26, nv=12, cap1="in")
    sleeve(b, j, 1.17, [(-0.05, 0.08), (0.05, 0.100), (0.2, 0.094), (0.62, 0.076), (0.9, 0.070), (1.17, 0.054)], start=0.11, nu=20, nv=22, cap1=None)
    cuff(b, w, 1.165, 0.052, 0.07, 0.010)
    b.mirrored(first)
    ob = b.finish()
    wrinkle(ob, 0.10, 0.007, lambda p: math.exp(-((abs(p.x) - 0.40 - 0.64 * math.sin(0.698)) / 0.10) ** 2) if abs(p.x) > 0.5 else 0.35 * ease(-0.45, -0.7, p.z), 4, (0.7, 0.7, 1.8))
    return ob


def top_winter():
    """A wool coat: a fleece collar and cuffs, a flap pocket either side, four big buttons."""
    wo = material("Wool (chosen colour)", "#C9C9C9", tint=True, rough=0.95, sheen=0.7, bump=("weave", 0.022, 0.35))
    fl = material("Fleece", "#F3EFE8", rough=1.0, sheen=0.6, bump=("fleece", 0.030, 0.9))
    bt = material("Wooden button", "#8A5A3A", rough=0.4, coat=0.3)
    b = Piece("top_winter.body", "torso", "top")
    room = [(-0.2, 0.03), (0.0, 0.040), (0.3, 0.052), (0.62, 0.062), (0.9, 0.075), (1.35, 0.13)]

    def out(p, a, v, z):
        # the front overlaps: the edge of the left side lies over the right
        x = p.x
        if math.cos(a) < 0:
            k = 1 / (1 + math.exp((x - 0.045) / 0.004))
            return p + Vector((0, -0.012 * k, 0))
        return p
    bodice(b, wo, top=0.10, dip=0.05, hem=-1.30, room=room, nu=120, nv=48, out=out, square=2.25)

    def skin(x, z, o=0.0):
        w_, d, y = torso(z)
        r = curve(room, -z) + 0.012
        k = min(0.98, abs(x) / (w_ + r))
        return Vector((x, y - (d + r * 1.15) * (1 - k ** 2.25) ** (1 / 2.25) - o, z))
    for z in (-0.24, -0.50, -0.76, -1.02):
        c = skin(-0.012, z)
        b.ball(c, (0.030, 0.012, 0.030), bt, 16, 6, turn=None)
    for s in (-1, 1):
        def flap(u, v, s=s):
            x = s * 0.205 + (u - 0.5) * 0.20
            z = -0.80 - v * 0.085 + 0.012 * (2 * abs(u - 0.5)) ** 4 * (v > 0.5)
            return skin(x, z, 0.004 + 0.010 * math.sin(math.pi * min(1, v + 0.25)))
        b.grid(flap, 12, 5, wo, closed=False)

    # the collar: a soft roll of fleece round the neck, its two ends meeting at the top button
    path, rad = [], []
    for i in range(49):
        t = i / 48
        a = (t - 0.5) * 2 * (math.pi + 0.030)
        f = front(a)
        z = 0.130 - 0.105 * ease(0.45, 1.0, f)
        path.append(round_at(z, a, 0.050 + 0.020 * f, square=2.0))
        rad.append(0.080 * (0.94 + 0.06 * math.cos(TAU * t * 8)) * (0.62 + 0.38 * ease(0, 0.045, min(t, 1 - t))))
    b.tube(path, rad, fl, 14, squash=0.8, up=(0, 0, 1))
    b.tie = "arm"
    first = len(b.v)
    sleeve(b, wo, 1.12, [(-0.085, 0.01), (-0.07, 0.07), (-0.03, 0.125), (0.04, 0.142), (0.2, 0.135), (0.62, 0.112), (0.95, 0.092), (1.12, 0.080)], nu=28, nv=28, cap1=None)

    def fcuff(u, v):
        a = TAU * u
        t = v * 2 - 1
        q = 0.074 + 0.034 * math.sqrt(max(0, 1 - t * t)) * (1 + 0.10 * math.sin(a * 7 + 2 * math.sin(a * 2)))
        return arm_point(1, 1.10 + t * 0.065, -math.sin(a) * q, -math.cos(a) * q)
    b.grid(fcuff, 32, 9, fl, cap0="in", cap1="in")
    # the lining closes the sleeve round the wrist: nobody looks up an empty sleeve
    b.grid(lambda u, v: arm_point(1, 1.125, -math.sin(TAU * u) * lerp(0.080, 0.002, v), -math.cos(TAU * u) * lerp(0.080, 0.002, v)), 20, 3, material("Lining", "#6E6660", rough=0.95))
    b.mirrored(first)
    ob = b.finish()
    wrinkle(ob, 0.13, 0.013, lambda p: (math.exp(-((abs(p.x) - 0.40 - 0.64 * math.sin(0.698)) / 0.13) ** 2) + 0.35) if abs(p.x) > 0.5 else 0.5 * ease(-0.3, -0.7, p.z), 2, (0.7, 0.7, 1.5))
    return ob


def top_party():
    """A plain T-shirt, all of it in sequins."""
    q = material("Sequins (chosen colour)", "#C6C6C6", tint=True, rough=0.22, metal=0.55, spec=0.6, bump=("sequins", 0.017, 0.30))
    s = satin()
    b = Piece("top_party.body", "torso", "top")
    bodice(b, q, top=0.10, dip=0.05, hem=-1.02, room=[(-0.2, 0.014), (0.0, 0.020), (0.3, 0.034), (0.62, 0.046), (0.9, 0.044), (1.2, 0.05)], nu=60, nv=36)
    neck_ring(b, s, top=0.105, dip=0.05, r=0.015, room=0.018)
    b.tie = "arm"
    first = len(b.v)
    sleeve(b, q, 0.34, CAP + [(0.15, 0.118), (0.34, 0.124)], nu=28, nv=16, cap1=None)
    cuff(b, s, 0.34, 0.120, 0.03, 0.009)
    b.mirrored(first)
    ob = b.finish()
    wrinkle(ob, 0.2, 0.014, lambda p: ease(-0.2, -0.6, p.z), 6, (0.6, 0.6, 1.4))
    return ob


ALL = [top_princess, top_fairy, top_mermaid, top_hero, top_winter, top_party]
