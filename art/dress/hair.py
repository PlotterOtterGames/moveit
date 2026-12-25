"""The hair: wigs over the player's own. Each is a cap of smooth thick locks (the way a doll's hair is moulded), leaving the face free. What hangs
below the jaw swings by itself."""
import math

from mathutils import Matrix, Vector, noise

from doll import skull
from kit import torso, HEAD, Piece, clamp, curve, ease, lerp, material
from tops import TAU, satin

LINE = [(0, 0.150), (30, 0.140), (55, 0.105), (75, 0.040), (95, -0.030), (115, -0.075), (180, -0.13)]     # the hairline: height by the angle from the front


def strands():
    return material("Hair (chosen colour)", "#C4C4C4", tint=True, rough=0.42, spec=0.45, sheen=0.1, bump=("strands", 0.030, 0.35))


def direction(turn, height):
    """From the head's middle: turn (degrees from the front, + = the viewer's right), height -1..1."""
    a = math.radians(turn)
    r = math.sqrt(max(0.0, 1 - height * height))
    return Vector((math.sin(a) * r, -math.cos(a) * r, height))


def lock(b, mat, path, wide, thick=0.45, around=10, tip=0.0, root=0.55, twist=0.0, up=None, ridge=0.0):
    """One lock: thin at the root, full in the middle, closing at the tip."""
    pts = smooth(path, 5)
    n = len(pts)

    def r(t):
        k = lerp(root, 1.0, ease(0, 0.25, t)) * (1 - ease(0.55, 1.0, t) * (1 - tip))
        return max(0.0015, wide * k)
    b.tube(pts, r, mat, around, squash=thick, up=up, twist=twist)


def smooth(path, per=5):
    P = [Vector(p) for p in path]
    out = []
    for i in range(len(P) - 1):
        p0, p1, p2, p3 = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        for k in range(per):
            t = k / per
            out.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    out.append(P[-1])
    return out


def cap(b, mat, off=0.030, line=None, part=0.0, grooves=26, depth=0.0045, low=-0.13, volume=0.0, nu=104, nv=26, flow=None):
    """The hair lying on the head from a parting at the top down to the hairline: a shell with shallow grooves running the way it's combed."""
    line = line or LINE

    def fn(u, v):
        turn = 360 * u - 180            # from behind round to behind
        edge = curve(line, abs(turn))
        # from the crown to the edge, along the skull
        top = math.pi / 2
        bot = math.asin(clamp(edge / 0.21, -0.95, 0.95))
        e = lerp(top, bot, v ** 0.92)
        d = Vector((math.sin(math.radians(turn)) * math.cos(e), -math.cos(math.radians(turn)) * math.cos(e), math.sin(e)))
        g = math.sin(math.radians(turn) * grooves + 2.2 * v + (flow or 0) * v * math.sin(math.radians(turn))) * depth * ease(0.05, 0.35, v)
        r = off * lerp(0.75, 1.0, math.sin(math.pi * min(1, v * 0.9 + 0.1))) * (1 - 0.55 * ease(0.86, 1.0, v)) + g + volume * math.sin(math.pi * clamp(v)) * abs(math.sin(math.radians(turn)))
        p = skull(d, r, 0.55)
        p.x += part * 0.0
        # the parting: a soft valley from the forehead to the crown
        k = math.exp(-((p.x - part) / 0.010) ** 2) * (1 if d.y < 0.2 else 0) * ease(0.02, 0.12, v)
        return p + (HEAD - p).normalized() * 0.004 * k
    b.grid(fn, nu, nv, mat, cap1="in")


def fringe(b, mat, spans, off=0.032, thick=0.42):
    """Locks over the forehead: (turn at the root, height there, turn at the tip, height there, width)."""
    for t0, h0, t1, h1, w in spans:
        path = []
        for i in range(5):
            t = i / 4
            a, h = lerp(t0, t1, t ** 1.2), lerp(h0, h1, t)
            path.append(skull(direction(a, h), off + 0.012 * math.sin(math.pi * t)))
        lock(b, mat, path, w, thick, tip=0.12, root=0.8, up=None)


def hang(b, mat, turn, h, points, wide, thick=0.5, off=0.030, wave=0.0, phase=0.0, tip=0.05, around=10, twist=0.0, root=0.7):
    """A lock from the head falling free: points = [(x, y, z)] below the head in the template's space."""
    p0 = skull(direction(turn, h), off)
    path = [skull(direction(turn, min(0.95, h + 0.25)), off * 0.7), p0] + [Vector(p) for p in points]
    s = smooth(path, 6)
    n = len(s)
    for i in range(n):
        t = i / (n - 1)
        k = ease(0.2, 0.6, t)
        s[i] = s[i] + Vector((math.sin(phase + t * 11) * wave * k, math.cos(phase * 1.7 + t * 9) * wave * 0.5 * k, 0))

    def r(t):
        return max(0.002, wide * lerp(root, 1.0, ease(0, 0.3, t)) * (1 - ease(0.6, 1.0, t) * (1 - tip)))
    b.tube(s, r, mat, around, squash=thick, twist=twist)


def dollhair():
    """The doll's own: a round bob to the jaw, parted at one side, the fringe swept across the forehead, one plain clip."""
    m = material("Her hair (chosen colour)", "#C8C8C8", tint=True, rough=0.60, spec=0.30, sheen=0.1, bump=("strands", 0.030, 0.22))
    b = Piece("dollhair.front", "head", "hair")
    n = 11                              # soft locks round the head

    def shell(u, v, inside=False):
        turn = 360 * u - 180            # from behind round to behind
        t = abs(turn)
        a = math.radians(turn)
        k = 0.5 + 0.5 * math.cos(a * n)                         # 0 between two locks, 1 on one
        end = lerp(-0.205, -0.190, ease(70, 180, t)) + 0.008 * (1 - k)
        z = lerp(end, 0.135, ease(60, 34, t))
        way = 0.30 + max(0.0, -z) - 0.30 * math.asin(clamp(z / 0.212)) / (math.pi / 2)       # over the crown, then straight down
        w = v * way
        z = 0.212 * math.cos(w / 0.30 * math.pi / 2) if w < 0.30 else 0.30 - w
        s = clamp(z / 0.212, 0.0, 0.9995)
        ce = math.sqrt(max(0.0, 1 - s * s))
        d = Vector((math.sin(a) * ce, -math.cos(a) * ce, s))
        off = curve([(-0.21, 0.010), (-0.185, 0.029), (-0.14, 0.043), (-0.06, 0.046), (0.03, 0.040), (0.12, 0.036), (0.2118, 0.031)], z)
        off += 0.0080 * (k ** 0.7 - 0.55) * ease(0.17, -0.10, z)
        p = skull(d, 0.0, 0.0) - HEAD
        narrow = curve([(-0.21, 0.85), (-0.13, 0.93), (-0.05, 0.99), (0.0, 1.0)], z)
        q = Vector((p.x * narrow, p.y * (narrow if d.y < 0 else lerp(narrow, 1, 0.35)), 0))
        h = math.hypot(d.x, d.y) + 1e-9
        g = off - (0.014 if inside else 0.0)
        if s > 0:
            return HEAD + p + d.normalized() * g
        return HEAD + Vector((q.x + d.x / h * g, q.y + d.y / h * g, z))
    b.grid(shell, n * 7, 20, m, cap1="in")
    b.grid(lambda u, v: shell(u, lerp(0.50, 0.985, v), True), 36, 4, m, flip=True)

    def sweep(upper, lower, grooves, full, nu=16, nv=18):
        """One side of the fringe, all of a piece, combed from the parting to the temple: its upper and its lower edge as (turn, height) stops."""
        up, lo = smooth([(*q, 0) for q in upper], 8), smooth([(*q, 0) for q in lower], 8)

        def on(c, t):
            k = t * (len(c) - 1)
            i = min(len(c) - 2, int(k))
            return c[i].lerp(c[i + 1], k - i)

        def fn(u, v):
            x = min(1.0, u * 1.18)                              # past the lower edge it turns under
            q = on(up, v).lerp(on(lo, v), x)
            off = 0.031 + full * math.sin(math.pi * clamp(x * 0.92)) ** 0.8 * lerp(0.6, 1.0, math.sin(math.pi * clamp(v * 0.9 + 0.1)))
            off += 0.0028 * math.sin(x * grooves * TAU) * ease(0.0, 0.2, v) * ease(1.0, 0.9, x)
            under = clamp((u - 1 / 1.18) / (1 - 1 / 1.18))
            off -= 0.020 * under
            return skull(direction(q.x, clamp(q.y + 0.03 * under, -0.99, 0.985)), off)
        flip = upper[0][0] < upper[-1][0]
        b.grid(fn, nu, nv, m, closed=False, flip=flip)
    sweep([(16, 0.985), (-14, 0.93), (-46, 0.80), (-74, 0.52), (-84, 0.16)], [(20, 0.70), (0, 0.47), (-26, 0.33), (-50, 0.20), (-70, -0.06)], 3.5, 0.016)
    sweep([(16, 0.985), (34, 0.93), (58, 0.80), (78, 0.50), (86, 0.14)], [(18, 0.72), (30, 0.52), (44, 0.35), (58, 0.16), (71, -0.08)], 2.5, 0.013, nu=13, nv=14)
    # the clip
    ends = [skull(direction(lerp(47, 60, i / 8), lerp(0.53, 0.27, i / 8)), 0.0465) for i in range(9)]
    b.tube(ends, lambda t: 0.0100 * max(0.25, 1 - abs(2 * t - 1) ** 5) ** 0.5, material("Clip", "#E8776B", rough=0.6, spec=0.3), 8, squash=0.45, up=(0.8, -0.6, 0.25))
    ob = b.finish()
    ob["both"] = 1
    return ob


def sheaf(b, m, s, part, end, wave, spread=1.0, grooves=7, thick=0.030, nu=22, nv=44, phase=0.0, bow=1.0):
    """The hair of one side in front of the shoulder, all of a piece: from the parting, round the face, down over the chest. Grooves run with it,
    it waves as one, its ends come together in a few points."""
    lines = []
    for i in range(nu + 1):
        u = i / nu
        w = lerp(-1, 1, u)
        pts = [skull(Vector((part * 6 + s * 0.02, lerp(-0.62, 0.35, u), 0.80)), 0.026),
               skull(direction(s * lerp(33, 88, u), lerp(0.66, 0.72, u)), 0.034),
               skull(direction(s * lerp(56, 100, u), 0.30), 0.036),
               skull(direction(s * lerp(68, 106, u), -0.10), 0.036, 0.3),
               Vector((s * lerp(0.158, 0.200, u) * bow, lerp(-0.095, 0.035, u), 0.27)),
               Vector((s * lerp(0.130, 0.245, u) * lerp(1, spread, 0.5), lerp(-0.150, -0.035, u), 0.10)),
               Vector((s * lerp(0.105, 0.265, u) * spread, lerp(-0.205, -0.120, u), lerp(0.10, end, 0.36))),
               Vector((s * lerp(0.110, 0.265, u) * spread, lerp(-0.220, -0.160, u), lerp(0.10, end, 0.68))),
               Vector((s * lerp(0.150, 0.225, u) * spread, lerp(-0.215, -0.170, u), end + 0.05 * abs(w) + 0.030 * math.sin(u * TAU * 1.5 + phase)))]
        lines.append(smooth(pts, 7))
    n = len(lines[0]) - 1

    def at(u, v):
        k = u * nu
        i = min(nu - 1, int(k))
        q = v * n
        j = min(n - 1, int(q))
        A = lines[i][j].lerp(lines[i][j + 1], q - j)
        B = lines[i + 1][j].lerp(lines[i + 1][j + 1], q - j)
        p = A.lerp(B, k - i)
        f = ease(0.40, 0.75, v)
        z = p.z
        return p + Vector((math.sin(z * 15 + phase + u * 1.1) * wave * f, math.cos(z * 15 + phase + u * 1.1) * wave * 0.55 * f, 0))

    def fn(u, v):
        # round the sheaf: across its face, back along its inside
        t = u * 2
        out = t <= 1
        x = t if out else 2 - t
        v2 = v
        p = at(x, v2)
        c = HEAD + Vector((0, 0.02, 0)) if p.z > 0.30 else Vector((0, 0.10, p.z))
        d = (p - c)
        d.z *= 0.4
        d = d.normalized()
        g = 0.0060 * math.sin(x * grooves * TAU + 1.6 * math.sin(v * 5 + phase)) * ease(0.03, 0.2, v)
        th = thick * math.sin(math.pi * clamp(x * 0.92 + 0.04)) ** 0.5 * (1 - 0.6 * ease(0.8, 1.0, v))
        return p + d * (th * 0.5 + g) if out else p - d * th * 0.6
    b.grid(fn, 60, nv, m, cap1="flat", flip=(s > 0))


def crown(b, m, part, grooves=30):
    """The top and back of the head under long hair, combed from the parting."""
    cap(b, m, off=0.027, part=part, grooves=grooves, line=[(0, 0.168), (25, 0.160), (45, 0.120), (70, 0.03), (100, -0.05), (180, -0.13)])


def hair_long():
    """Long loose waves with a side parting."""
    m = strands()
    f = Piece("hair_long.front", "hair", "hair")
    crown(f, m, -0.02)
    sheaf(f, m, -1, -0.02, -0.40, 0.020, phase=0.4)
    sheaf(f, m, 1, -0.02, -0.46, 0.020, phase=1.9)
    f.finish()
    k = Piece("hair_long.back", "hair", "back")
    back_fall(k, m, -0.62, 0.225, waves=0.012)
    return k.finish()


def back_fall(b, m, end, half, waves=0.0, y=0.10, grooves=17, spread=1.12, taper=0.72):
    """The hair behind the shoulders, one soft curtain with grooves, waving, thinner to its ends."""
    def fn(u, v):
        a = TAU * u
        z = lerp(0.52, end, v)
        t = clamp((0.45 - z) / (0.45 - end))
        w = half * lerp(0.62, 1, ease(0.52, 0.34, z)) * lerp(0.80, spread, ease(0, 0.5, t)) * lerp(1, taper, ease(0.55, 1.0, t))
        d = lerp(0.10, 0.062, t) * lerp(0.5, 1, ease(0.52, 0.34, z)) * lerp(1, 0.5, ease(0.7, 1, t))
        x = -math.sin(a)
        g = 1 + 0.05 * math.sin(x * grooves + math.sin(z * 9) * 1.4) * ease(0.05, 0.3, t)
        lift = waves * math.sin(z * 17 + x * 2.5) * ease(0.1, 0.5, t)
        zz = z - 0.05 * ease(0.8, 1.0, t) * (math.sin(x * 9) * 0.5 + 0.5 - abs(x) * 1.4)
        # lies on the back, never in it
        bw, bd, by = torso(max(-1.3, z))
        rest = by + bd * math.sqrt(max(0.05, 1 - min(0.95, (x * w / bw) ** 2))) + 0.012 if z < 0.30 else -1
        return Vector((x * w * g + lift * 1.3, max(y + 0.035 * t + math.cos(a) * d * g + lift, rest + d * (0.55 + 0.45 * math.cos(a)) * g + lift * 0.3), zz))
    b.grid(fn, 72, 34, m, cap0="flat", cap1="flat")


def hair_buns():
    """Two buns high on the head, a bob's fringe."""
    m = strands()
    s_ = satin()
    b = Piece("hair_buns.front", "hair", "hair")
    cap(b, m, grooves=30)
    fringe(b, m, [(-46, 0.74, -40, 0.30, 0.030), (-26, 0.80, -23, 0.30, 0.032), (-6, 0.82, -7, 0.28, 0.033), (14, 0.82, 10, 0.29, 0.033), (33, 0.78, 26, 0.31, 0.031), (50, 0.72, 42, 0.31, 0.029)])
    for s in (-1, 1):
        c = HEAD + Vector((s * 0.128, 0.015, 0.215))

        def bun(d, p, s=s):
            # wound round: a groove that spirals from the middle out
            t = math.atan2(d.z, d.x) + 5.2 * math.acos(clamp(-d.y * 0.8 + d.z * 0.4, -1, 1))
            return p * (1 + 0.055 * math.sin(t * 2))
        b.ball(c, (0.086, 0.080, 0.082), m, 40, 24, shape=bun)
        ring = [c + Matrix.Rotation(s * 0.42, 3, "Y") @ Vector((math.cos(TAU * i / 20) * 0.064, math.sin(TAU * i / 20) * 0.060, -0.062)) for i in range(20)]
        b.tube(ring, 0.014, material("Hair tie", "#F2EFEA", rough=0.6, sheen=0.3), 8, closed=True, up=(0, 0, 1))
        hang(b, m, s * 60, 0.36, [(s * 0.166, -0.080, 0.42), (s * 0.170, -0.080, 0.32), (s * 0.158, -0.082, 0.225)], 0.022, 0.6, tip=0.15)
    return b.finish()


def hair_braid():
    """Hair combed back into one thick plait over the shoulder."""
    m = strands()
    b = Piece("hair_braid.front", "hair", "hair")
    cap(b, m, part=0.035, grooves=28)
    for s in (-1, 1):
        hang(b, m, s * 62, 0.40, [(s * 0.170, -0.075, 0.43), (s * 0.176, -0.060, 0.32), (s * 0.150, -0.030, 0.235)], 0.036, 0.5, tip=0.3)
    # the plait: three strands taking turns to go over; it starts under the cap at the back of the head and comes round the neck
    # just under the ear (lower it went behind a raised shoulder)
    path = smooth([(0.015, 0.150, 0.420), (0.065, 0.158, 0.345), (0.128, 0.100, 0.275), (0.176, 0.000, 0.215), (0.198, -0.095, 0.120), (0.205, -0.170, -0.03), (0.200, -0.205, -0.20), (0.190, -0.212, -0.36), (0.182, -0.212, -0.50)], 14)
    n = len(path)
    for k in range(3):
        pts, rad = [], []
        for i, p in enumerate(path):
            t = i / (n - 1)
            a = t * TAU * 5.0 + TAU * k / 3
            w = 0.040 * (1 - 0.35 * t) * lerp(0.55, 1.0, ease(0, 0.12, t))
            pts.append(p + Vector((math.sin(a) * w, -0.55 * math.sin(2 * a) * w, 0)))
            rad.append(0.036 * (1 - 0.32 * t) * lerp(0.7, 1.0, ease(0, 0.10, t)))
        b.tube(pts, rad, m, 10, squash=0.8)
    e = path[-1]
    b.tube([e + Vector((0, 0, 0.012)), e + Vector((0, 0, -0.018))], 0.036, material("Hair tie", "#F2EFEA", rough=0.6, sheen=0.3), 12)
    lock(b, m, [e, e + Vector((0.004, -0.004, -0.06)), e + Vector((-0.002, 0, -0.13))], 0.042, 0.8, tip=0.05, root=0.6)
    return b.finish()


def ringlet(b, m, path, r, turns, phase=0.0):
    """One curl: a lock wound round itself, thick in the middle, small at its end."""
    pts = smooth(path, 7)
    n = len(pts) - 1
    frames = []
    side = Vector((1, 0, 0))
    for i, p in enumerate(pts):
        d = (pts[min(n, i + 1)] - pts[max(0, i - 1)]).normalized()
        side = (side - d * side.dot(d)).normalized()
        frames.append((p, side.copy(), d.cross(side).normalized()))

    def fn(u, v):
        q = v * n
        i = min(n - 1, int(q))
        f = q - i
        p = frames[i][0].lerp(frames[i + 1][0], f)
        s = frames[i][1].lerp(frames[i + 1][1], f)
        k = frames[i][2].lerp(frames[i + 1][2], f)
        a = TAU * u
        w = r * ease(-0.10, 0.22, v) * (1 - 0.62 * ease(0.62, 1.0, v))
        t = phase + v * turns * TAU
        # the lock's own way round, and the groove between its windings
        c = s * math.cos(t) + k * math.sin(t)
        g = 1 + 0.26 * math.cos(a - t) - 0.10 * math.cos(2 * (a - t))
        return p + c * w * 0.26 + (s * math.cos(a) + k * math.sin(a)) * w * g
    b.grid(fn, 14, max(18, int(turns * 11)), m, cap0="flat", cap1="flat")


def hair_curly():
    """Bouncy ringlets to the shoulders, falling from a side parting."""
    m = strands()
    b = Piece("hair_curly.front", "hair", "hair")
    k = Piece("hair_curly.back", "hair", "back")
    cap(b, m, off=0.034, part=-0.03, grooves=22, depth=0.006, line=[(0, 0.178), (28, 0.160), (46, 0.105), (62, 0.02), (100, -0.05), (180, -0.13)])
    k.ball(HEAD + Vector((0, 0.06, -0.06)), (0.180, 0.11, 0.200), m, 24, 14)
    rnd = lambda i, j: noise.noise(Vector((i * 1.7 + 0.3, j * 2.1 + 0.7, 0.5)))
    # rows of locks: (turn, height they leave the head at, where they end, how far out)
    rows = [(range(0, 6), 66, 23, 0.34, 0.10, 0.054, 0.018), (range(0, 6), 58, 25, 0.62, 0.22, 0.048, 0.048), (range(0, 6), 74, 22, 0.05, 0.03, 0.052, -0.012)]
    for j, (cnt, first, step, up, end, r, out) in enumerate(rows):
        for i in cnt:
            for s in (-1, 1):
                turn = s * (first + step * i + 5 * rnd(i, j + s))
                if abs(turn) > 184:
                    continue
                back = ease(70, 130, abs(turn))
                d0 = direction(turn, up)
                e = lerp(end, end - 0.05, back) + 0.05 * rnd(i + 9, j * s)
                p0 = skull(d0, 0.022)
                o = direction(turn * 1.02, 0.0)
                rr = 0.186 + out + 0.02 * rnd(i, j * 3 + s)
                p1 = skull(direction(turn, up * 0.45), 0.050 + out)
                mid = HEAD + Vector((o.x * rr, o.y * (rr + 0.02) + 0.012, 0))
                p2 = Vector((mid.x * 1.02, mid.y, lerp(HEAD.z - 0.05, e, 0.35)))
                p3 = Vector((mid.x * (1.03 + 0.05 * rnd(i, j)), mid.y, e))
                if e < 0.10:            # over the shoulders and the back
                    p3.y += (0.05 if mid.y > 0 else -0.05)
                ringlet(b if abs(turn) < 100 else k, m, [p0, p1, p2, p3], r * (1 + 0.15 * rnd(i, j + 5 * s)), 2.6 + 1.6 * (p0.z - e), phase=rnd(j, i) * 9)
    # two over the forehead
    for turn, tip, r in ((20, 40, 0.042), (-24, -44, 0.038)):
        ringlet(b, m, [skull(direction(turn * 0.3, 0.9), 0.030), skull(direction(turn, 0.80), 0.050), skull(direction(tip, 0.50), 0.052), skull(direction(tip * 1.25, 0.22), 0.040)], r, 2.2, phase=turn)
    b.finish()
    return k.finish()


def hair_ponytail():
    """A high ponytail, combed back smooth."""
    m = strands()
    b = Piece("hair_ponytail.front", "hair", "hair")
    cap(b, m, grooves=34, depth=0.0040)
    for s in (-1, 1):
        hang(b, m, s * 56, 0.42, [(s * 0.160, -0.088, 0.44), (s * 0.168, -0.080, 0.34), (s * 0.156, -0.085, 0.255)], 0.017, 0.6, tip=0.12)
    b.finish()
    k = Piece("hair_ponytail.back", "hair", "back")
    c = Vector((0.0, 0.135, 0.66))
    ring = [c + Vector((math.cos(TAU * i / 20) * 0.050, 0.02 + math.sin(TAU * i / 20) * 0.022, 0.01 + math.sin(TAU * i / 20) * 0.040)) for i in range(20)]
    k.tube(ring, 0.017, satin(), 8, closed=True, up=(0, 1, 0.5))
    for i in range(9):
        a = TAU * i / 9
        r = 0.055 if i else 0.0
        o = Vector((math.cos(a) * r, math.sin(a) * r * 0.6, 0))
        lock(k, m, [c + o * 0.5, c + Vector((0.05, 0.075, 0.055)) + o * 1.1, c + Vector((0.150, 0.085, -0.04)) + o * 1.6, c + Vector((0.225, 0.075, -0.24)) + o * 1.6, c + Vector((0.235, 0.06, -0.46)) + o * 1.3,
                    c + Vector((0.205, 0.055, -0.66)) + o * 0.5], 0.058, 0.75, tip=0.08, root=0.5)
    return k.finish()


def hair_mermaid():
    """Very long hair in big loose curls."""
    m = strands()
    f = Piece("hair_mermaid.front", "hair", "hair")
    crown(f, m, 0.0)
    sheaf(f, m, -1, 0.0, -0.78, 0.038, spread=1.12, phase=0.0, thick=0.040, nv=56, bow=1.06)
    sheaf(f, m, 1, 0.0, -0.74, 0.038, spread=1.12, phase=2.2, thick=0.040, nv=56, bow=1.06)
    f.finish()
    k = Piece("hair_mermaid.back", "hair", "back")
    back_fall(k, m, -1.02, 0.25, waves=0.030, spread=1.25, taper=0.62)
    return k.finish()


ALL = [dollhair, hair_long, hair_buns, hair_braid, hair_curly, hair_ponytail, hair_mermaid]
