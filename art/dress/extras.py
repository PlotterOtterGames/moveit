"""What goes on the head, the face, the back and in the hand. One material or two each, plain shapes, nothing stuck on for sparkle's sake."""
import math

from mathutils import Matrix, Vector, noise

from doll import on_face, skull
from kit import torso, HEAD, Piece, clamp, curve, ease, lerp, material
from hair import direction, smooth
from tops import TAU, satin, star


def gold(tint=True):
    return material("Metal (chosen colour)", "#DADADA", tint=True, rough=0.22, metal=0.55, spec=0.8) if tint else material("Gold", "#E8B23A", rough=0.28, metal=1.0)


def circlet(z, off=0.045, n=64, tilt=0.0):
    """A ring round the head at the height z above its middle, resting on the hair."""
    out = []
    for i in range(n):
        a = TAU * i / n
        d = direction(math.degrees(a), clamp(z / 0.212, -0.99, 0.99))
        p = skull(d, off)
        p.z += tilt * p.y
        out.append(p)
    return out


# ------------------------------------------------------------------------------------------------ on the head

def head_crown():
    """A plain crown: a band and seven rounded points, a pearl on each."""
    g = gold()
    pearl = material("Pearl", "#F6F1EA", rough=0.18, coat=0.5)
    b = Piece("head_crown.crown", "head", "head")
    n = 7

    def wall(u, v, inner=False):
        a = TAU * u
        k = (u * n) % 1.0
        up = 0.5 + 0.5 * math.cos(TAU * k)
        h = 0.072 + 0.085 * up ** 1.6
        z = lerp(h, 0.0, v)
        r = 0.150 + 0.022 * (z / 0.15)
        t = 0.005 if inner else 0.0
        return HEAD + Vector((-math.sin(a) * (r - t), math.cos(a) * (r + 0.012 - t) + 0.012, 0.172 + z))
    b.grid(lambda u, v: wall(u, v), 140, 9, g)
    b.grid(lambda u, v: wall(u, v, True), 140, 4, g, flip=True)
    for z, r in ((0.004, 0.0085), (0.046, 0.0050)):
        ring = [HEAD + Vector((-math.sin(TAU * i / 48) * (0.152 + 0.022 * z / 0.15), math.cos(TAU * i / 48) * (0.164 + 0.022 * z / 0.15) + 0.012, 0.172 + z)) for i in range(48)]
        b.tube(ring, r, g, 8, closed=True, up=(0, 0, 1))
    for i in range(n):
        a = TAU * i / n
        b.ball(HEAD + Vector((-math.sin(a) * 0.173, math.cos(a) * 0.185 + 0.012, 0.172 + 0.166)), 0.0155, pearl, 12, 8)
    ob = b.finish()
    ob["both"] = 1
    return ob


def head_tiara():
    """A thin silver hoop rising to one snowflake."""
    g = gold()
    b = Piece("head_tiara.tiara", "head", "head")
    hoop = []
    for i in range(41):
        t = i / 40 * 2 - 1
        hoop.append(skull(direction(t * 98, lerp(0.70, 0.36, abs(t) ** 1.4)), 0.036))
    b.tube(hoop, 0.0065, g, 8)
    c = skull(direction(0, 0.70), 0.042) + Vector((0, -0.006, 0.050))
    for k in range(6):
        a = TAU * k / 6 + TAU / 4
        d = Vector((math.cos(a), 0, math.sin(a)))
        s = Vector((-math.sin(a), 0, math.cos(a)))
        L = 0.056
        b.tube([c, c + d * L], [0.0050, 0.0040], g, 7)
        for f in (0.52, 0.80):
            for e in (-1, 1):
                b.tube([c + d * L * f, c + d * (L * f + 0.013) + s * e * 0.015], [0.0036, 0.0028], g, 6)
    # leaves of frost along the hoop, smaller to the sides
    for i in range(1, 6):
        for e in (-1, 1):
            t = e * i / 6.4
            p = skull(direction(t * 98, lerp(0.70, 0.36, abs(t) ** 1.4)), 0.038)
            h = 0.044 * (1 - 0.13 * i)
            b.tube([p, p + Vector((e * h * 0.35, 0, h * 0.6)), p + Vector((e * h * 0.45, 0, h))], [0.0050, 0.0065, 0.0015], g, 6)
    return b.finish()


def blossom(b, at, out, r, petal, heart, n=5, spin=0.0, cup=0.35):
    """An open flower facing `out`."""
    out = Vector(out).normalized()
    side = out.cross(Vector((0, 0, 1)) if abs(out.z) < 0.9 else Vector((1, 0, 0))).normalized()
    up = side.cross(out).normalized()
    for i in range(n):
        a = TAU * i / n + spin
        d = side * math.cos(a) + up * math.sin(a)
        e = out.cross(d)

        def fn(u, v, d=d, e=e):
            x = u * 2 - 1
            k = math.sin(math.pi * clamp(lerp(0.10, 0.93, v))) ** 0.6
            L = r * v
            lift = r * cup * v ** 2 + r * 0.14 * (1 - x * x) * math.sin(math.pi * v) * -1 + r * 0.10 * x * x
            return at + d * L + e * (x * r * 0.42 * k) + out * (lift + 0.002 * (i % 2))
        b.grid(fn, 6, 7, petal, closed=False, flip=False)
    b.ball(at + out * r * 0.10, r * 0.24, heart, 10, 6)


def leaf(b, at, d, out, L, mat, w=0.36):
    d, out = Vector(d).normalized(), Vector(out).normalized()
    e = out.cross(d).normalized()

    def fn(u, v):
        x = u * 2 - 1
        k = math.sin(math.pi * clamp(lerp(0.03, 0.98, v ** 0.8))) ** 0.8
        return Vector(at) + d * (L * v) + e * (x * L * w * k * 0.5) + out * (L * 0.16 * math.sin(math.pi * v) + abs(x) * L * 0.07 * k)
    b.grid(fn, 6, 7, mat, closed=False)


def head_flowers():
    """A wreath: five open flowers in front, small ones and leaves round the back."""
    p = material("Petal (chosen colour)", "#DCDCDC", tint=True, rough=0.65, sheen=0.4)
    w = material("White petal", "#FBF7F1", rough=0.65, sheen=0.3)
    h = material("Flower heart", "#F2B93B", rough=0.7)
    g = material("Leaf", "#6FA05A", rough=0.6, sheen=0.2)
    b = Piece("head_flowers.wreath", "head", "head")
    ring = circlet(0.118, 0.040, tilt=-0.10)
    b.tube(ring, 0.009, g, 7, closed=True, up=(0, 0, 1))

    def at(turn):
        a = turn / 360 * 64
        i = int(math.floor(a))
        return ring[i % 64].lerp(ring[(i + 1) % 64], a - i)
    for turn, r, m in ((0, 0.062, p), (27, 0.052, w), (-28, 0.054, w), (52, 0.056, p), (-54, 0.054, p), (80, 0.044, w), (-82, 0.044, w), (108, 0.044, p), (-110, 0.044, p), (145, 0.040, w), (-148, 0.040, w), (180, 0.044, p)):
        q = at(turn)
        o = (q - HEAD - Vector((0, 0, 0.06))).normalized()
        blossom(b, q + o * 0.012, o, r, m, h, spin=turn * 0.7)
    for turn in (13, -14, 40, -41, 66, -68, 95, -96, 128, -130, 162, -165):
        q = at(turn)
        o = (q - HEAD).normalized()
        s = 1 if turn > 0 else -1
        t = Vector((math.cos(math.radians(turn)), math.sin(math.radians(turn)), 0)) * s
        leaf(b, q + o * 0.006, t * 0.7 + Vector((0, 0, 0.8 if int(abs(turn)) % 2 else -0.7)), o, 0.058, g)
    ob = b.finish()
    ob["both"], ob["sheets"] = 1, "petals"
    return ob


def hoop(b, m, r=0.0095, turn=84):
    """A hairband: close to the head, its thin ends tucked into the hair above the ears."""
    pts = []
    for i in range(33):
        t = lerp(-1, 1, i / 32)
        e = math.radians(t * turn)
        d = Vector((math.sin(e), -0.12, math.cos(e)))
        pts.append(skull(d, lerp(0.032, -0.004, abs(t) ** 2.2)))
    b.tube(pts, lambda t: r * (1 - 0.45 * abs(2 * t - 1) ** 4), m, 8, squash=0.8, up=(0, -1, 0))


def head_catears():
    """A hairband with two soft cat's ears."""
    m = material("Plush (chosen colour)", "#C9C9C9", tint=True, rough=1.0, sheen=0.8, bump=("fleece", 0.012, 0.35))
    i_ = material("Pink felt", "#F3B7B4", rough=0.9, sheen=0.4)
    b = Piece("head_catears.band", "head", "head")
    hoop(b, m)
    for s in (-1, 1):
        base = skull(Vector((s * 0.52, -0.08, 0.85)), 0.030)
        ax = Vector((s * 0.36, 0.02, 0.93)).normalized()
        across = Vector((ax.z, 0, -ax.x)).normalized()

        def ear(u, v, inner=False, base=base, ax=ax, across=across):
            a = TAU * u
            t = v
            k = (1 - t ** 1.55) ** 0.85
            w, d = 0.070 * k + 0.004, 0.026 * k + 0.003
            x, y = -math.sin(a), math.cos(a)
            front = max(0, -y)
            return base + ax * (0.135 * t) + across * (x * w) + Vector((0, y * d + 0.016 * front * math.cos(x * 1.5) * k, 0))
        b.grid(lambda u, v: ear(u, 1 - v), 28, 14, m, cap0="flat")

        def felt(u, v, base=base, ax=ax, across=across):
            x = u * 2 - 1
            t = lerp(0.10, 0.80, v)
            k = (1 - (t / 0.84) ** 1.5) ** 0.85 if t < 0.84 else 0
            return base + ax * (0.135 * t) + across * (x * 0.046 * k) + Vector((0, -0.0165 * (1 - t ** 1.55) ** 0.85 * (1 - 0.35 * x * x) - 0.004, 0))
        b.grid(lambda u, v: felt(u, 1 - v), 10, 10, i_, closed=False)
    ob = b.finish()
    ob["both"] = 1
    return ob


def head_unicorn():
    """A hairband with a spiral horn and two small white ears."""
    g = gold()
    w = material("White plush", "#F6F2EC", rough=1.0, sheen=0.7, bump=("fleece", 0.012, 0.3))
    i_ = material("Pink felt", "#F3B7B4", rough=0.9, sheen=0.4)
    b = Piece("head_unicorn.band", "head", "head")
    hoop(b, w)
    base = skull(Vector((0, -0.15, 0.99)), 0.026)               # it stands on the band
    ax = Vector((0, -0.24, 0.97)).normalized()
    x_, y_ = Vector((1, 0, 0)), ax.cross(Vector((1, 0, 0)))

    def horn(u, v):
        t = 1 - v
        a = TAU * u
        r = 0.031 * (1 - t) ** 0.85 + 0.0025
        q = 1 + 0.17 * math.sin(a + t * 26) * (1 - t * 0.4)
        return base + ax * (0.185 * t) + x_ * (math.cos(a) * r * q) - y_ * (math.sin(a) * r * q)
    b.grid(horn, 26, 60, g, cap0="flat", flip=True)
    for s in (-1, 1):
        bs = skull(Vector((s * 0.55, -0.08, 0.82)), 0.028)
        d = Vector((s * 0.55, -0.02, 0.84)).normalized()
        ac = Vector((d.z, 0, -d.x)).normalized()

        def ear(u, v, bs=bs, d=d, ac=ac):
            a = TAU * u
            t = 1 - v
            k = max(0.0, math.sin(math.pi * lerp(0.30, 1.0, t))) ** 0.8
            x, y = -math.sin(a), math.cos(a)
            return bs + d * (0.095 * t) + ac * (x * (0.034 * k + 0.002)) + Vector((0, y * (0.016 * k + 0.002), 0))
        b.grid(ear, 20, 12, w, cap0="flat")

        def felt(u, v, bs=bs, d=d, ac=ac):
            x = u * 2 - 1
            t = lerp(0.82, 0.12, v)
            k = max(0.0, math.sin(math.pi * lerp(0.30, 1.0, t))) ** 0.8
            return bs + d * (0.095 * t) + ac * (x * 0.020 * k) + Vector((0, -(0.016 * k) * (1 - 0.3 * x * x) - 0.004, 0))
        b.grid(felt, 8, 8, i_, closed=False)
    ob = b.finish()
    ob["both"] = 1
    return ob


def head_sunhat():
    """A straw hat with a wide soft brim and a ribbon."""
    st = material("Straw", "#E3BE7C", rough=0.8, bump=("straw", 0.012, 0.6))
    s = satin()
    b = Piece("head_sunhat.hat", "head", "head")
    c = HEAD + Vector((0, 0.020, 0.122))
    tip = Matrix.Rotation(math.radians(-5), 3, "X")               # its front up

    def shell(u, v, off=0.0):
        a = TAU * u
        x, y = -math.sin(a), math.cos(a)
        if v < 0.55:                    # the crown: a soft dome
            t = v / 0.55
            e = lerp(math.pi / 2 - 0.02, 0.0, t)
            k = 0.62
            rr = math.copysign(abs(math.cos(e)) ** k, 1) * 0.192
            z = 0.165 * abs(math.sin(e)) ** k
            return c + tip @ Vector((x * rr, y * rr * 1.06, z + off))
        t = (v - 0.55) / 0.45
        r = 0.192 + 0.175 * t
        z = -0.012 * math.sin(math.pi * t) - 0.030 * t ** 2 + 0.014 * math.sin(a * 2 + 0.6) * t ** 2 + 0.010 * math.sin(a * 5) * t ** 2
        return c + tip @ Vector((x * r, y * r * 1.03, z - 0.02 * abs(x) * t + off))
    b.grid(shell, 64, 34, st, cap0="flat")
    b.grid(lambda u, v: shell(u, lerp(0.56, 1.0, v), -0.006), 64, 8, st, flip=True)
    rim = [shell(i / 64, 1.0, -0.003) for i in range(64)]
    b.tube(rim, 0.0065, st, 7, closed=True, up=(0, 0, 1))

    def rib(u, v):
        a = TAU * u
        t = v * 2 - 1
        r = 0.192 + 0.006 * math.sqrt(max(0, 1 - abs(t) ** 5)) - 0.004 * (1 - v)
        return c + tip @ Vector((-math.sin(a) * r, math.cos(a) * r * 1.06, 0.030 - t * 0.026))
    b.grid(rib, 56, 6, s)
    ob = b.finish()
    ob["both"] = 1
    return ob


# ------------------------------------------------------------------------------------------------ on the face

def rim_and_glass(b, frame, glass, outline, cx, s, r=0.0075, y=-0.178, cz=0.004, wrap=0.35):
    """One eye of a pair of glasses."""
    pts = [Vector((s * cx + s * p[0], y + wrap * max(0, abs(cx + p[0]) - 0.03) ** 2 * 6, HEAD.z + cz + p[1])) for p in outline]
    if s < 0:
        pts = pts[::-1]
    b.tube(pts, r, frame, 9, closed=True, up=(0, -1, 0), squash=0.9)
    n = len(pts)
    c = sum(pts, Vector()) / n
    b.grid(lambda u, v: c.lerp(pts[int(round(u * n)) % n], 1 - v * 0.98) + Vector((0, 0.002 - 0.006 * v, 0)), n, 2, glass, flip=True, cap1="flat")


def arms_and_bridge(b, frame, edge, z=0.012, y=-0.176, gap=0.018, r=0.0065):
    for s in (-1, 1):
        b.tube(smooth([(s * edge, y + 0.012, HEAD.z + z), (s * (edge + 0.014), y + 0.035, HEAD.z + z), (s * 0.172, -0.05, HEAD.z + z), (s * 0.172, 0.03, HEAD.z + z - 0.01)], 4), r, frame, 7)
    b.tube(smooth([(-gap, y, HEAD.z + z - 0.002), (0, y - 0.005, HEAD.z + z + 0.007), (gap, y, HEAD.z + z - 0.002)], 4), r, frame, 7)


def glass(name, colour, rough=0.08):
    return material(name, colour, rough=rough, spec=0.8, coat=0.6)


def heart(r, n=36):
    out = []
    for i in range(n):
        t = TAU * i / n
        out.append((16 * math.sin(t) ** 3 / 16 * r, (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t) + 2.4) / 16 * r))
    return out


def plastic():
    return material("Plastic (chosen colour)", "#D4D4D4", tint=True, rough=0.22, spec=0.6, coat=0.4)


def tinted_glass():
    m = material("Tinted glass (chosen colour)", "#8C8C8C", tint=True, rough=0.10, spec=0.8, coat=0.7)
    return m


def face_hearts():
    b = Piece("face_hearts.glasses", "head", "face")
    f, g = plastic(), tinted_glass()
    for s in (-1, 1):
        rim_and_glass(b, f, g, heart(0.056), 0.068, s)
    arms_and_bridge(b, f, 0.124, 0.022, gap=0.016)
    return b.finish()


def face_stars():
    b = Piece("face_stars.glasses", "head", "face")
    f, g = plastic(), tinted_glass()
    for s in (-1, 1):
        rim_and_glass(b, f, g, star(0.066, 0.56, 5, 4), 0.070, s)
    arms_and_bridge(b, f, 0.130, 0.016, gap=0.012)
    return b.finish()


def rounded(w, h, k=3.2, n=36, slant=0.0, drop=0.0):
    out = []
    for i in range(n):
        a = TAU * i / n
        c, s = math.cos(a), math.sin(a)
        x = math.copysign(abs(c) ** (2 / k), c) * w
        z = math.copysign(abs(s) ** (2 / k), s) * h
        out.append((x, z + slant * x - drop * max(0, z) * 0 + (0.012 * ease(0.2, 1, x / w) if z > 0 else 0)))
    return out


def face_sunglasses():
    b = Piece("face_sunglasses.glasses", "head", "face")
    f = plastic()
    g = glass("Dark glass", "#2A2630")
    for s in (-1, 1):
        rim_and_glass(b, f, g, rounded(0.053, 0.040, 2.8, slant=0.10), 0.070, s, r=0.0085)
    arms_and_bridge(b, f, 0.128, 0.022, gap=0.016, r=0.0075)
    return b.finish()


def mask(b, m, outline, holes, off=0.012, thick=0.006, grid=(44, 9)):
    """A half mask lying on the face: outline(t) -> (top z, bottom z) for t -1..1 across; holes: eye openings."""
    nu, nv = grid

    def at(u, v, o):
        t = u * 2 - 1
        x = t * 0.146
        top, bot = outline(t)
        z = lerp(top, bot, v)
        k = min(0.985, abs(x) / 0.150)
        y = -0.158 * math.sqrt(1 - k * k * 0.90) - 0.006
        return Vector((x, y - o, HEAD.z + z))
    return at


def _eye_mask(name, outline, m, eye, trim=None):
    b = Piece(name, "head", "face")
    # two rings, one round each eye, meeting at the nose: the openings are left out by construction
    nu, nv = 48, 8
    for s in (-1, 1):
        def edge(a):
            """The mask's edge seen from the eye, in the direction a."""
            d = (math.cos(a), math.sin(a))
            lo, hi = 0.0, 0.20
            for _ in range(24):
                mid = (lo + hi) / 2
                x, z = 0.066 + d[0] * mid, d[1] * mid
                t, bo = outline(clamp(x / 0.150, -1, 1))
                inside = x >= -0.0005 and x <= 0.150 and bo <= z <= t
                lo, hi = (mid, hi) if inside else (lo, mid)
            return lo

        def fn(u, v, s=s, back=0.0):
            a = TAU * u
            ex, ez = eye(a)
            r0 = math.hypot(ex, ez)
            r = lerp(r0, max(edge(a), r0 + 0.004), v)
            x, z = 0.066 + math.cos(a) * r, math.sin(a) * r
            k = min(0.985, x / 0.158)
            y = -0.172 * math.sqrt(1 - k * k * 0.82) - 0.004 - 0.004 * math.sin(math.pi * v) + back + (0.004 if v in (0.0, 1.0) and back == 0 else 0)
            return Vector((s * x, y, HEAD.z + 0.002 + z))
        b.grid(lambda u, v: fn(u, v), nu * 2, nv, m, flip=(s > 0))
        if trim:
            ring = [fn(i / 48, 0.0) + Vector((0, -0.004, 0)) for i in range(48)]
            b.tube(ring if s > 0 else ring[::-1], 0.0042, trim, 6, closed=True, up=(0, -1, 0))
    return b


def almond(w, h, lift):
    def eye(a):
        c, s = math.cos(a), math.sin(a)
        return (c * w, s * h * (1 - 0.25 * abs(c)) + lift * c)
    return eye


def face_mask():
    """A masquerade half mask in satin, with a gold edge round the eyes."""
    def outline(t):
        x = abs(t)
        top = 0.060 + 0.030 * math.sin(math.pi * clamp(x * 0.95)) + 0.030 * ease(0.55, 1.0, x) - 0.018 * math.exp(-(x / 0.12) ** 2)
        bot = -0.046 - 0.010 * math.sin(math.pi * clamp(x * 1.1)) + 0.075 * ease(0.62, 1.0, x) + 0.030 * math.exp(-(x / 0.16) ** 2)
        return top, bot
    b = _eye_mask("face_mask.mask", outline, satin(), almond(0.032, 0.021, 0.006), gold(False))
    return b.finish()


def face_hero():
    """A plain hero's mask."""
    def outline(t):
        x = abs(t)
        top = 0.044 + 0.016 * math.sin(math.pi * clamp(x)) - 0.012 * math.exp(-(x / 0.12) ** 2)
        bot = -0.040 + 0.040 * ease(0.55, 1.0, x) + 0.028 * math.exp(-(x / 0.16) ** 2)
        return top, bot
    m = material("Felt (chosen colour)", "#CCCCCC", tint=True, rough=0.8, sheen=0.4)
    return _eye_mask("face_hero.mask", outline, m, almond(0.031, 0.021, 0.004)).finish()


def face_cheeks():
    """A small painted heart on each cheek."""
    from doll import decal
    m = material("Face paint (chosen colour)", "#D8D8D8", tint=True, rough=0.6)
    b = Piece("face_cheeks.hearts", "head", "face")
    for s in (-1, 1):
        pts = [(s * 0.088 + p[0], -0.066 + p[1]) for p in heart(0.026, 28)]
        decal(b, pts, m, 0.006)
    return b.finish()


# ------------------------------------------------------------------------------------------------ on the back

def panel(b, m, edge, y=0.0, dome=0.02, thick=0.004, nu=48, nv=8, root=(0.05, -0.14), veins=None):
    """One wing from its outline (x, z), seen from the front, for the viewer's right; swept a little back."""
    n = len(edge)
    c = Vector((root[0], 0, root[1]))

    def at(u, v, side):
        k = u * n
        i = int(k) % n
        p = Vector((lerp(edge[i][0], edge[(i + 1) % n][0], k - int(k)), 0, lerp(edge[i][1], edge[(i + 1) % n][1], k - int(k))))
        q = c.lerp(p, 1 - v * 0.98)
        far = (q - c).length
        t = thick * (0.35 + 0.65 * (v > 0.001))
        r = veins(q.x, q.z) if veins else 0.0
        return Vector((q.x, 0.19 + y + 0.16 * far * far - dome * math.sin(math.pi * clamp(v)) + (t + r if side else -t - r), q.z))
    a = sum(edge[i][0] * edge[(i + 1) % n][1] - edge[(i + 1) % n][0] * edge[i][1] for i in range(n))
    b.grid(lambda u, v: at(u, v, 0), nu, nv, m, flip=a > 0, cap1="flat")
    b.grid(lambda u, v: at(u, v, 1), nu, nv, m, flip=a < 0, cap1="flat")


def closed_curve(pts, per=6):
    n = len(pts)
    out = []
    for i in range(n):
        p0, p1, p2, p3 = (Vector((*pts[(i + k - 1) % n], 0)) for k in range(4))
        for k in range(per):
            t = k / per
            q = 0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)
            out.append((q.x, q.y))
    return out


def ribs(b, m, lines, y=0.0, r=0.006, root=(0.05, -0.14)):
    c = Vector((root[0], 0, root[1]))
    for line in lines:
        pts = []
        for p in line:
            q = Vector((p[0], 0, p[1]))
            far = (q - c).length
            pts.append(Vector((q.x, 0.19 + y + 0.16 * far * far - 0.012, q.z)))
        n = len(pts)
        b.tube(smooth(pts, 4), lambda t: r * (1.15 - 0.75 * t), m, 6)


def back_fairy():
    """Four clear wings with a few fine veins."""
    m = material("Wing (chosen colour)", "#EDEDED", tint=True, rough=0.25, spec=0.6, coat=0.3)
    v = material("Vein (chosen colour)", "#B4B4B4", tint=True, rough=0.4)
    b = Piece("back_fairy.wings", "wing", "back")
    up = closed_curve([(0.05, -0.12), (0.20, 0.10), (0.44, 0.42), (0.70, 0.66), (0.90, 0.72), (0.95, 0.56), (0.84, 0.32), (0.62, 0.08), (0.34, -0.10)])
    lo = closed_curve([(0.05, -0.18), (0.26, -0.16), (0.52, -0.24), (0.68, -0.42), (0.66, -0.60), (0.50, -0.66), (0.32, -0.54), (0.16, -0.34)])
    panel(b, m, lo, 0.012, nu=48)
    panel(b, m, up, 0.0, nu=54)
    ribs(b, v, [[(0.05, -0.13), (0.34, 0.20), (0.66, 0.52), (0.88, 0.66)], [(0.05, -0.13), (0.38, 0.10), (0.70, 0.34), (0.90, 0.52)], [(0.05, -0.13), (0.36, 0.0), (0.62, 0.14), (0.78, 0.28)]], 0.0)
    ribs(b, v, [[(0.05, -0.18), (0.32, -0.26), (0.54, -0.38), (0.64, -0.50)], [(0.05, -0.18), (0.26, -0.34), (0.42, -0.50), (0.50, -0.60)]], 0.012, 0.005)
    ob = _both(b)
    ob["alpha"] = 0.62
    return ob


def _both(b):
    b.mirrored(0)
    ob = b.finish()
    ob["both"] = 1
    return ob


def back_butterfly():
    """Butterfly wings: a dark border, two colours, a row of white spots."""
    dark = material("Dark border", "#33283C", rough=0.7, sheen=0.3)
    m = material("Wing cloth (chosen colour)", "#D8D8D8", tint=True, rough=0.6, sheen=0.4)
    lt = material("Wing cloth, light (chosen colour)", "#F2F2F2", tint=True, rough=0.6, sheen=0.4)
    wh = material("White spot", "#FAF6EF", rough=0.7)
    b = Piece("back_butterfly.wings", "wing", "back")
    up = [(0.05, -0.12), (0.16, 0.16), (0.38, 0.48), (0.66, 0.66), (0.90, 0.64), (0.98, 0.44), (0.90, 0.20), (0.66, 0.00), (0.34, -0.13)]
    lo = [(0.05, -0.17), (0.32, -0.14), (0.62, -0.18), (0.80, -0.34), (0.76, -0.56), (0.58, -0.70), (0.40, -0.66), (0.26, -0.48), (0.14, -0.30)]

    def shrink(pts, k, c):
        return [(c[0] + (p[0] - c[0]) * k, c[1] + (p[1] - c[1]) * k) for p in pts]
    for pts, c, y in ((lo, (0.46, -0.38), 0.014), (up, (0.56, 0.26), 0.0)):
        root = c
        panel(b, dark, closed_curve(pts), y, dome=0.0, root=root, nu=54, nv=5)
        for k, mt, dy in ((0.80, m, 0.007), (0.44, lt, 0.013)):
            q = closed_curve(shrink(pts, k, (c[0] - 0.05 * (k < 0.5), c[1])))
            for sg in (-1, 1):
                panel(b, mt, q, y + sg * dy, dome=0.0, thick=0.003, root=root, nu=54, nv=4)
        # the spots, evenly along the outer border
        e = closed_curve(shrink(pts, 0.905, c), 10)
        n = len(e)
        a0, a1 = (0.34, 0.74) if y == 0.0 else (0.30, 0.72)
        for i in range(6):
            p = e[int(lerp(a0, a1, i / 5) * n) % n]
            far = math.hypot(p[0] - root[0], p[1] - root[1])
            for sg in (-1, 1):
                b.ball(Vector((p[0], 0.19 + y + 0.16 * far * far + sg * 0.005, p[1])), (0.017, 0.006, 0.017), wh, 10, 4)
    return _both(b)


def back_angel():
    """Feathered wings: three rows of long feathers from a rounded shoulder."""
    m = material("Feather (chosen colour)", "#E9E9E9", tint=True, rough=0.75, sheen=0.5)
    b = Piece("back_angel.wings", "wing", "back")
    arm_ = smooth([(0.05, 0.22, -0.16), (0.20, 0.25, 0.10), (0.42, 0.29, 0.34), (0.66, 0.34, 0.44), (0.86, 0.40, 0.36)], 10)
    n = len(arm_) - 1

    def feather(p, d, L, w, y):
        d = Vector(d).normalized()
        e = Vector((d.z, 0, -d.x)).normalized()

        def fn(u, v):
            x = u * 2 - 1
            k = (1 - ease(0.62, 1.0, v) ** 1.5) ** 0.5 * lerp(0.55, 1, ease(0, 0.25, v))
            bend = 0.10 * L * v * v
            return p + d * (L * v) + e * (x * w * max(k, 0.03) - bend * 0.4) + Vector((0, y - 0.012 * (1 - x * x) - 0.006 * math.exp(-(x / 0.12) ** 2) + 0.05 * v * v, 0))
        b.grid(fn, 6, 9, m, closed=False)
    for row, (cnt, L0, L1, w, y, t0, t1) in enumerate(((11, 0.36, 0.66, 0.056, 0.030, 0.12, 1.0), (11, 0.24, 0.40, 0.050, 0.012, 0.08, 0.97), (12, 0.14, 0.22, 0.044, -0.004, 0.04, 0.97))):
        for i in range(cnt):
            t = lerp(t0, t1, i / (cnt - 1))
            q = t * n
            j = min(n - 1, int(q))
            p = arm_[j].lerp(arm_[j + 1], q - j)
            a = lerp(-1.62, -0.62, t ** 1.4) if row == 0 else lerp(-1.62, -0.80, t ** 1.3)
            feather(p, (math.cos(a), 0, math.sin(a)), lerp(L0, L1, math.sin(math.pi * lerp(0.15, 0.72, t))), w, y + 0.002 * (i % 2))
    b.tube(arm_, lambda t: 0.046 * (1 - 0.35 * t) * (0.6 + 0.4 * ease(0, 0.2, t)), m, 10, squash=0.7)
    return _both(b)


def cloth_back(name, m, length, hem_w, folds, lining=None):
    """A cloak hanging behind the body from one shoulder's end to the other, in long folds, its edges coming forward beside the arms. It hangs from a
    yoke (`yoke`) that lies over the shoulders: its first hand's breadth is under that."""
    b = Piece(name + ".cloth", "cape", "back")

    def fn(u, v, off=0.0):
        t = u * 2 - 1
        z = lerp(0.075, -length, v) - 0.150 * abs(t) ** 2.6 * (1 - v)          # its top follows the shoulders down to their ends
        w = lerp(0.470, hem_w, ease(0, 1, v) ** 0.8) - 0.080 * ease(0.20, 0.03, v)          # (its corners stay under the yoke)
        k = ease(0, 0.55, v)
        f = math.sin(t * folds + 0.9 * math.sin(t * 5) + 0.3) * lerp(0.004, 0.058, k)
        f2 = math.sin(t * folds * 2.3 + 1.0) * 0.012 * v
        y = lerp(0.150, 0.345, ease(0, 0.8, v)) - lerp(0.150, 0.200, v) * abs(t) ** 2.4 + f + f2
        x = t * w * (1 - 0.03 * math.cos(t * folds) * v)
        bw, bd, by = torso(max(-1.3, z))
        if abs(x) < bw:                             # never into the back
            y = max(y, by + bd * (1 - (abs(x) / bw) ** 2.3) ** (1 / 2.3) + lerp(0.030, 0.085, k) + 0.3 * f)
        return Vector((x, y + off, z + 0.012 * math.sin(t * folds) * v))
    b.grid(lambda u, v: fn(u, v), 90, 26, lining or m, closed=False, flip=False)
    b.grid(lambda u, v: fn(u, v, 0.012), 90, 26, m, closed=False, flip=True)
    return b, fn


def yoke(b, mat, low, off, gap=0.10, nu=84, nv=12, soft=None, dip=0.075, top=0.112):
    """What a cape hangs from: cloth lying round the neck and over both shoulders, open in front by `gap` (radians) either side of the middle. low(d): the
    height of its lower edge, d radians round from the front; off(v): how far off the body from the neck (0) to the edge (1)."""
    from kit import down_the_side, round_at

    def fn(u, v):
        d = lerp(gap, TAU - gap, u)
        f = max(0.0, math.cos(d))
        z = down_the_side(top - dip * f ** 1.5, low(min(d, TAU - d)), v)
        p = round_at(z, math.pi + d, off(v), square=lerp(2.0, 2.3, ease(0.12, 0.0, z)))
        return p + soft(d, v) if soft else p
    b.grid(fn, nu, nv, mat, closed=False)
    return fn


def back_cape():
    """A hero's cape: one cloth, from the button at the neck over both shoulders and down the back."""
    from kit import round_at
    m = satin()
    b, fn = cloth_back("back_cape", m, 2.05, 0.80, 13)
    ob = b.finish()
    ob["both"] = 1
    n = Piece("back_cape.neck", "torso", "sleeve")

    def low(d):                             # from the button it sweeps out over the chest to the shoulders' ends, then round behind
        return lerp(-0.030, -0.185, ease(0.08, 1.15, d)) + 0.030 * ease(1.7, 2.6, d)

    def pull(d, v):                         # soft folds running from the button
        e = min(d, TAU - d)
        return Vector((0, 0, 1)) * 0.007 * math.sin(v * 9.5 + 0.6) * ease(1.5, 0.3, e) * ease(0.0, 0.25, v)
    yoke(n, m, low, lambda v: 0.052 + 0.016 * math.sin(math.pi * min(1, v * 0.9)), soft=pull)
    neck = []
    for i in range(45):                     # a rolled edge round the neck
        d = lerp(0.09, TAU - 0.09, i / 44)
        neck.append(round_at(0.112 - 0.075 * max(0, math.cos(d)) ** 1.5, math.pi + d, 0.050, square=2.0))
    n.tube(neck, 0.016, m, 8)
    n.ball(round_at(0.012, math.pi, 0.066), (0.036, 0.018, 0.036), gold(False), 18, 8)
    e = n.finish()
    e["both"] = 1
    return ob


def back_cloak():
    """A long velvet cloak: a white fur collar over the shoulders, the same fur along its edge."""
    from kit import round_at
    m = material("Velvet (chosen colour)", "#C4C4C4", tint=True, rough=0.85, sheen=1.0)
    fl = material("Fleece", "#F3EFE8", rough=1.0, sheen=0.6, bump=("fleece", 0.030, 0.9))
    b, fn = cloth_back("back_cloak", m, 2.62, 0.95, 13)
    edge = [fn(0, i / 26) for i in range(0, 27)] + [fn(i / 60, 1) for i in range(1, 60)] + [fn(1, 1 - i / 26) for i in range(0, 27)]
    b.tube(edge, lambda t: 0.050 * (1 + 0.06 * math.sin(t * 190)), fl, 9, up=(0, 1, 0))
    ob = b.finish()
    ob["both"] = 1
    n = Piece("back_cloak.neck", "torso", "sleeve")

    def low(d):
        return lerp(-0.060, -0.215, ease(0.02, 1.10, d)) + 0.020 * ease(1.8, 2.7, d)

    def tufts(d, v):                        # thick and soft: fuller in the middle, a scalloped lower edge
        return Vector((0, 0, 0.012 * math.sin(d * 17) * ease(0.6, 1.0, v)))
    yoke(n, fl, low, lambda v: 0.040 + 0.050 * math.sin(math.pi * lerp(0.10, 0.94, v)) ** 0.7, gap=0.020, soft=tufts, top=0.128, dip=0.085)
    n.ball(round_at(0.000, math.pi, 0.100), (0.034, 0.020, 0.034), gold(False), 18, 8)
    e = n.finish()
    e["both"] = 1
    return ob


def back_dragon():
    """A dragon's wings: three fingers of bone, skin stretched between them."""
    m = material("Leather (chosen colour)", "#CFCFCF", tint=True, rough=0.55, spec=0.4)
    d = material("Bone (chosen colour)", "#9A9A9A", tint=True, rough=0.5, spec=0.4)
    b = Piece("back_dragon.wings", "wing", "back")
    tips = [(0.62, 0.62), (1.00, 0.30), (0.92, -0.16), (0.62, -0.46), (0.24, -0.50)]
    root, elbow = (0.05, -0.12), (0.40, 0.44)
    out = [root, (0.20, 0.20), elbow, (0.50, 0.55)]
    edge = []
    for i in range(len(tips)):
        edge.append(tips[i])
        if i + 1 < len(tips):
            a, c = Vector(tips[i]), Vector(tips[i + 1])
            for t in (0.25, 0.5, 0.75):
                q = a.lerp(c, t)
                inw = (Vector(elbow) - q).normalized()
                q = q + inw * 0.10 * math.sin(math.pi * t)
                edge.append((q.x, q.y))
    outline = out + edge
    dense = []
    for i in range(len(outline)):
        p, q = outline[i], outline[(i + 1) % len(outline)]
        for t in (0, 0.5):
            dense.append((lerp(p[0], q[0], t), lerp(p[1], q[1], t)))
    panel(b, m, dense, 0.0, dome=0.03, nu=len(dense), nv=8, root=(0.40, 0.10))
    bones_ = [[root, (0.20, 0.20), elbow, (0.62, 0.62)], [elbow, (0.72, 0.42), tips[1]], [elbow, (0.70, 0.18), tips[2]], [elbow, (0.54, 0.0), tips[3]]]
    for k, line in enumerate(bones_):
        for sg in (0, 1):
            pts = []
            for p in line:
                far = math.hypot(p[0] - 0.40, p[1] - 0.10)
                pts.append(Vector((p[0], 0.19 + 0.16 * far * far - 0.018 + 0.030 * sg, p[1])))
            b.tube(smooth(pts, 5), lambda t, k=k: (0.026 if k == 0 else 0.017) * (1.1 - 0.7 * t), d, 8)
    c = material("Claw", "#EFE6D6", rough=0.4)
    b.tube(smooth([(0.61, 0.20, 0.60), (0.645, 0.20, 0.68), (0.72, 0.21, 0.735)], 4), lambda t: 0.024 * (1 - t) + 0.002, c, 8)
    return _both(b)


# ------------------------------------------------------------------------------------------------ in the hand (the grip at 0, up = +z)

def hand_wand():
    b = Piece("hand_wand.wand", "held", "hand")
    m = plastic()
    w = material("White lacquer", "#F4F1EC", rough=0.3, coat=0.4)
    b.tube([(0, 0, -0.16), (0, 0, 0.44)], [0.017, 0.0135], w, 12)
    b.ball((0, 0, -0.165), 0.024, m, 12, 8)
    b.plate(star(0.125, 0.52, 5, 4), m, thick=0.034, at=(0, 0, 0.48), puff=0.022)
    ob = b.finish()
    ob["mode"], ob["tip"] = "along", (0.0, 0.48)
    return ob


def hand_bag():
    b = Piece("hand_bag.bag", "held", "hand")
    m = material("Leather bag (chosen colour)", "#CFCFCF", tint=True, rough=0.45, spec=0.5)
    g = gold(False)

    def body(u, v):
        a = TAU * u
        x, y = -math.sin(a), math.cos(a)
        z = lerp(-0.205, -0.43, v)
        w = lerp(0.128, 0.165, ease(0, 0.8, v)) * (1 - 0.10 * ease(0.85, 1, v))
        d = lerp(0.030, 0.058, ease(0, 0.8, v)) * (1 - 0.25 * ease(0.85, 1, v))
        k = 2 / 4.0
        return Vector((math.copysign(abs(x) ** k, x) * w, math.copysign(abs(y) ** (2 / 2.6), y) * d, z))
    b.grid(body, 48, 12, m, cap0="flat", cap1="flat")

    def flap(u, v):
        x = u * 2 - 1
        z = -0.198 - 0.135 * v * (1 - 0.45 * abs(x) ** 2.4)
        return Vector((x * lerp(0.130, 0.150, v), -0.036 - 0.028 * ease(0, 0.5, v) - 0.006 * math.sin(math.pi * v), z))
    b.grid(flap, 20, 8, m, closed=False)
    b.grid(lambda u, v: flap(u, v) + Vector((0, 0.008, 0)), 20, 8, m, closed=False, flip=True)
    b.ball((0, -0.070, -0.318), (0.019, 0.010, 0.019), g, 14, 6)
    b.tube(smooth([(-0.100, 0, -0.205), (-0.095, 0, -0.10), (-0.050, 0, -0.015), (0, 0, 0.0), (0.050, 0, -0.015), (0.095, 0, -0.10), (0.100, 0, -0.205)], 5), 0.0105, m, 8)
    ob = b.finish()
    ob["mode"], ob["both"] = "hang", 1
    return ob


def hand_bouquet():
    b = Piece("hand_bouquet.flowers", "held", "hand")
    p = material("Petal (chosen colour)", "#DCDCDC", tint=True, rough=0.65, sheen=0.4)
    w = material("White petal", "#FBF7F1", rough=0.65, sheen=0.3)
    h = material("Flower heart", "#F2B93B", rough=0.7)
    g = material("Leaf", "#6FA05A", rough=0.6, sheen=0.2)
    pa = material("Paper", "#EFE3CF", rough=0.9)

    def cone_(u, v):
        a = TAU * u
        z = lerp(0.165, -0.15, v)
        r = lerp(0.115, 0.022, v ** 0.8) + 0.007 * math.sin(a * 9) * (1 - v)
        return Vector((-math.sin(a) * r, math.cos(a) * r * 0.8, z + 0.018 * math.sin(a * 3) * (1 - v)))
    b.grid(cone_, 54, 10, pa, cap1="flat")
    b.tube([(-math.sin(TAU * i / 20) * 0.052, math.cos(TAU * i / 20) * 0.044, 0.0) for i in range(20)], 0.010, satin(), 8, closed=True, up=(0, 0, 1))
    for i, (x, y, z, r, m) in enumerate(((0, -0.075, 0.225, 0.064, p), (-0.082, -0.055, 0.200, 0.054, w), (0.085, -0.055, 0.205, 0.056, w), (-0.045, -0.035, 0.290, 0.056, p), (0.050, -0.030, 0.290, 0.054, p), (0.002, -0.01, 0.335, 0.048, w),
                                         (-0.115, 0.0, 0.255, 0.046, p), (0.118, 0.0, 0.260, 0.046, p))):
        c = Vector((x, y, z))
        blossom(b, c, (c - Vector((0, 0.10, 0.12))), r, m, h, spin=i * 0.8)
    for i, (x, z, dx, dz) in enumerate(((-0.10, 0.17, -0.8, 0.5), (0.10, 0.17, 0.8, 0.5), (-0.08, 0.31, -0.6, 0.8), (0.085, 0.31, 0.6, 0.8), (0.0, 0.17, 0.1, -0.6))):
        leaf(b, (x, -0.02, z), (dx, -0.1, dz), (0, -1, 0.1), 0.10, g)
    ob = b.finish()
    ob["mode"], ob["both"], ob["sheets"] = "upright", 1, "petals"
    return ob


def hand_mic():
    b = Piece("hand_mic.mic", "held", "hand")
    m = plastic()
    s = material("Steel mesh", "#C9CCD4", rough=0.35, metal=0.8, bump=("sequins", 0.010, 0.10))
    b.tube([(0, 0, -0.17), (0, 0, -0.165), (0, 0, 0.0), (0, 0, 0.145), (0, 0, 0.155)], [0.016, 0.021, 0.025, 0.033, 0.033], m, 16)
    b.tube([(0, 0, 0.150), (0, 0, 0.170)], 0.041, material("White lacquer", "#F4F1EC", rough=0.3, coat=0.4), 18)
    b.ball((0, 0, 0.215), (0.056, 0.056, 0.060), s, 20, 12)
    ob = b.finish()
    ob["mode"], ob["tip"] = "along", (0.0, 0.0)
    return ob


def hand_icecream():
    b = Piece("hand_icecream.cone", "held", "hand")
    w = material("Wafer", "#DDA45C", rough=0.75, bump=("straw", 0.030, 0.7))
    m = material("Ice cream (chosen colour)", "#DDDDDD", tint=True, rough=0.55, sheen=0.3)
    v = material("Vanilla", "#FBF3DE", rough=0.55, sheen=0.3)
    c = material("Cherry", "#C9283C", rough=0.2, coat=0.5)
    b.grid(lambda u, t: Vector((-math.sin(TAU * u) * lerp(0.064, 0.010, t), math.cos(TAU * u) * lerp(0.064, 0.010, t), lerp(0.10, -0.15, t))), 24, 10, w, cap1="flat", cap0="flat")

    def scoop(d, p):
        return p * (1 + 0.035 * noise.noise(d * 3.1)) + Vector((0, 0, -0.012 * ease(-0.1, -0.6, d.z) * (1 + math.sin(math.atan2(d.y, d.x) * 7))))
    b.ball((0, 0, 0.145), (0.080, 0.080, 0.070), v, 30, 14, shape=scoop)
    b.ball((0, 0, 0.245), (0.072, 0.072, 0.066), m, 30, 14, shape=scoop)
    b.ball((0.008, -0.012, 0.325), 0.023, c, 14, 9)
    b.tube(smooth([(0.008, -0.012, 0.343), (0.014, -0.012, 0.372), (0.030, -0.012, 0.392)], 4), 0.0028, material("Stalk", "#6B8F4E", rough=0.7), 6)
    ob = b.finish()
    ob["mode"] = "upright"
    return ob


def hand_balloon():
    """A round balloon: its knot at the origin (the game draws the string to the hand)."""
    b = Piece("hand_balloon.balloon", "held", "hand")
    m = material("Balloon (chosen colour)", "#D6D6D6", tint=True, rough=0.16, spec=0.6, coat=0.5)

    def shape(d, p):
        t = max(0.0, -d.z)
        return Vector((p.x * (1 - 0.30 * t ** 2.2), p.y * (1 - 0.30 * t ** 2.2), p.z * (1 + 0.10 * t)))
    b.ball((0, 0, 0.262), (0.200, 0.200, 0.220), m, 32, 20, shape=shape)
    b.grid(lambda u, v: Vector((-math.sin(TAU * u) * lerp(0.008, 0.021, v), math.cos(TAU * u) * lerp(0.008, 0.021, v), lerp(0.030, 0.0, v))), 12, 3, m, cap1="flat")
    ob = b.finish()
    ob["mode"] = "float"
    return ob


HEADS = [head_crown, head_tiara, head_flowers, head_catears, head_unicorn, head_sunhat]
FACES = [face_hearts, face_stars, face_sunglasses, face_mask, face_hero, face_cheeks]
BACKS = [back_fairy, back_butterfly, back_angel, back_cape, back_cloak, back_dragon]
HANDS = [hand_wand, hand_bag, hand_bouquet, hand_mic, hand_icecream, hand_balloon]
ALL = HEADS + FACES + BACKS + HANDS
