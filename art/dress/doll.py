"""The doll in the boutique, one of Tundu's own characters: a friendly girl with big dark eyes, round cheeks and a short bob, in a white top and shorts.
The body is one object; her eyes and her mouth are objects of their own, a few of each (open, shut, happy; a smile, a grin, an "oh"): the game shows
one pair of eyes and one mouth at a time. Her head is drawn at a real head's size (the game makes it ties.DOLL_HEAD times as big)."""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Vector

from kit import (HEAD, Piece, arm_point, clamp, curve, down_the_side, ease, lerp, material, round_at, srgb, torso)

RX, RZU, RZD, RYF, RYB = 0.152, 0.212, 0.205, 0.150, 0.172
TAU = 2 * math.pi


def skull(d, off=0.0, soft=1.0):
    """The head the wigs, hats and glasses are made for: the point in the direction d from its middle, `off` away from it. The doll's own head
    (`head`) is the same from the eyes up."""
    d = Vector(d).normalized()
    rz = RZU if d.z >= 0 else RZD
    ry = RYB if d.y >= 0 else RYF
    p = Vector((d.x * (RX + off), d.y * (ry + off), d.z * (rz + off)))
    t = max(0.0, -d.z)
    p.x *= 1 - 0.24 * t * t * soft
    p.y *= 1 - (0.10 if d.y < 0 else 0.30) * t * t * soft
    return HEAD + p


CHIN = 0.186                        # how far her chin is below the eyes


def bump(x, z, cx, cz, rx, rz):
    return math.exp(-((x - cx) / rx) ** 2 - ((z - cz) / rz) ** 2)


def head(d, off=0.0):
    """Her head: the skull above the eyes, round cheeks and a small chin below them, a button of a nose."""
    d = Vector(d).normalized()
    h = math.hypot(d.x, d.y) + 1e-9
    hx, hy = d.x / h, d.y / h
    s = d.z
    if s >= 0:
        ring, rz = math.sqrt(max(0.0, 1 - s * s)), RZU
    else:
        n = 2.30
        ring, rz = max(0.0, 1 - abs(s) ** n) ** (1 / n), CHIN
    t = max(0.0, -s)
    ry = RYB if hy >= 0 else RYF
    p = Vector((hx * RX * ring, hy * ry * ring, s * rz))
    p.x *= 1 - 0.10 * t ** 3
    if hy > 0:
        p.y *= 1 - 0.34 * t * t
    x, z, f = p.x, p.z, ease(0.0, 0.5, -hy)
    out = 0.0
    for sg in (-1, 1):
        out += 0.0070 * bump(x, z, sg * 0.086, -0.078, 0.042, 0.036)            # cheeks
        out -= 0.0050 * bump(x, z, sg * 0.064, 0.012, 0.034, 0.034)             # where the eyes lie
    out += 0.0050 * bump(x, z, 0, -0.158, 0.034, 0.020)                         # the chin
    out -= 0.0030 * bump(x, z, 0, -0.128, 0.036, 0.012)
    r2 = (x / 0.0185) ** 2 + ((z + 0.050) / (0.0145 if z < -0.050 else 0.0215)) ** 2
    out += 0.0150 * math.exp(-r2 ** 1.35)                                       # the nose: a button
    q = p.normalized() * (out * f)
    return HEAD + p + q + p.normalized() * off


def on_face(x, z, off=0.0):
    """Her face at the place (x, z) from the head's middle, seen from in front."""
    d = Vector((x / RX, -math.sqrt(max(0.05, 1 - min(0.95, (x / RX) ** 2 + (z / RZU) ** 2))), z / (RZU if z >= 0 else CHIN)))
    for _ in range(24):
        p = head(d) - HEAD
        d.x += (x - p.x) / RX * 0.8
        d.z += (z - p.z) / RZU * 0.8
        d.y = -math.sqrt(max(0.02, 1 - min(0.98, d.x ** 2 + d.z ** 2)))
    e = 0.004                       # straight out of the skin there
    a, b = head(d + Vector((e, 0, 0))) - head(d - Vector((e, 0, 0))), head(d + Vector((0, 0, e))) - head(d - Vector((0, 0, e)))
    n = a.cross(b).normalized()
    if n.y > 0:
        n = -n
    return head(d) + n * off


def decal(b, pts, mat, off=0.002, rings=2):
    """A flat patch lying on the face: pts (x, z) from the head's middle."""
    c = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts))
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    if area > 0:
        pts = pts[::-1]
    n = len(pts)

    def fn(u, v):
        p = pts[int(round(u * n)) % n]
        k = 1 - v * 0.95
        return on_face(c[0] + (p[0] - c[0]) * k, c[1] + (p[1] - c[1]) * k, off)
    b.grid(fn, n, rings, mat, cap1="flat")


def oval(cx, cz, rx, rz, n=18, turn=0.0, k=2.0):
    out = []
    for i in range(n):
        a = TAU * i / n
        x, z = math.copysign(abs(math.cos(a)) ** (2 / k), math.cos(a)) * rx, math.copysign(abs(math.sin(a)) ** (2 / k), math.sin(a)) * rz
        out.append((cx + x * math.cos(turn) - z * math.sin(turn), cz + x * math.sin(turn) + z * math.cos(turn)))
    return out


def stroke(b, pts, mat, wide, off=0.0015, flat=0.55, around=6):
    """A drawn line on the face: pts (x, z); wide(t) half its width."""
    b.tube([on_face(x, z, off) for x, z in pts], wide, mat, around, squash=flat)


# ------------------------------------------------------------------------------------------------ the body

def skin():
    """Her skin: one colour, warmer where the attribute "Blush" is painted (cheeks, nose, ears, fingers, knees)."""
    m = material("Skin", "#F6CBAD", rough=0.66, sheen=0.12, spec=0.3)
    nt = m.node_tree
    if "Blush" not in nt.nodes:
        p = nt.nodes["Principled BSDF"]
        a = nt.nodes.new("ShaderNodeVertexColor")
        a.name = a.label = "Where"
        a.layer_name = "Blush"
        mix = nt.nodes.new("ShaderNodeMix")
        mix.name = mix.label = "Blush"
        mix.data_type = "RGBA"
        mix.inputs["A"].default_value = (*srgb("#F6CBAD"), 1)
        mix.inputs["B"].default_value = (*srgb("#EC8579"), 1)
        nt.links.new(a.outputs["Color"], mix.inputs["Factor"])
        nt.links.new(mix.outputs["Result"], p.inputs["Base Color"])
    return m


def blush(p):
    """How warm the skin is at a place of the body at rest."""
    q = p - HEAD
    w = 0.0
    if q.z > -0.25 and abs(q.x) < 0.2:
        f = ease(0.02, 0.07, -q.y)
        for s in (-1, 1):
            w += 0.62 * bump(q.x, q.z, s * 0.092, -0.066, 0.034, 0.024) * f
        w += 0.34 * bump(q.x, q.z, 0, -0.050, 0.016, 0.013) * f
        w += 0.30 * ease(0.150, 0.164, abs(q.x)) * ease(0.05, 0.03, abs(q.z + 0.012))
        return w
    s = 1 if p.x > 0 else -1
    d = Vector((s * math.sin(math.radians(40)), 0, -math.cos(math.radians(40))))
    along = (p - Vector((s * 0.40, 0, 0))).dot(d)
    if abs(p.x) > 0.55:
        w += 0.30 * ease(1.30, 1.40, along) + 0.16 * math.exp(-((along - 0.66) / 0.07) ** 2) * ease(0.0, 0.05, p.y)
    if p.z < -1.7:
        w += 0.22 * math.exp(-((p.z + 1.90) / 0.09) ** 2) * ease(0.0, 0.07, -p.y)
    return w


def body():
    sk = skin()
    top = material("White top", "#F4F1EC", rough=0.85, bump=("weave", 0.012, 0.12))
    short = material("Blue shorts", "#8FA9CC", rough=0.88, bump=("weave", 0.012, 0.18))
    b = Piece("doll.body", "torso", "doll")

    # neck, shoulders, trunk (what the clothes are cut for: kit.torso)
    rows = even(lambda v: 1 + 1.2 * math.exp(-((v - 0.45) / 0.22) ** 2), 14)

    def trunk(u, v):
        z = down_the_side(0.33, -0.22, rows[int(round(v * 14))])       # (no skin where the top always covers it)
        return round_at(z, TAU * u, 0, square=lerp(2.0, 2.3, ease(0.12, -0.1, z)))
    b.grid(trunk, 28, 14, sk)

    # a sleeveless top: a round neck, wide straps, its hem tucked into the shorts
    def shirt(u, v):
        a = TAU * u
        side, front = abs(math.sin(a)), math.cos(a) < 0
        z0 = lerp(-0.105 if front else -0.035, 0.064, ease(0.30, 0.84, side))
        z = down_the_side(z0, -0.90, v)
        return round_at(z, a, 0.010 + 0.004 * ease(-0.5, -0.8, z))
    b.grid(shirt, 36, 11, top, cap0="in")
    # the shorts: a waistband, round the hips, then a leg each
    b.grid(lambda u, v: round_at(lerp(-0.80, SPLIT, v), TAU * u, 0.020), 28, 4, short)
    edge = [b.uv[len(b.f) - 28 + i][1] for i in range(28)] + [b.uv[-1][2]]          # their lower edge on the picture
    b.grid(lambda u, v: round_at(-0.805 - 0.045 * v, TAU * u, 0.021 + 0.007 * math.sqrt(max(0, 1 - abs(v * 2 - 1) ** 4))), 28, 3, short, cap0="in")
    b.tie = "leg"
    first, fold = len(b.v), len(b.f)
    pants = legs(b, sk, short)
    shoe(b)
    b.tie = "arm"
    ARMR = [(-0.085, 0.004), (-0.07, 0.040), (-0.03, 0.070), (0.02, 0.084), (0.08, 0.089), (0.2, 0.081), (0.45, 0.069), (0.60, 0.060), (0.70, 0.061), (0.82, 0.059), (1.02, 0.045), (1.16, 0.0365), (1.235, 0.0325)]
    ROWS = even(lambda t: 0.6 + 1.3 * math.exp(-((t - 0.68) / 0.09) ** 2) + 1.2 * math.exp(-(t / 0.12) ** 2), 20, -0.085, 1.235)

    def arm(u, v):
        s = ROWS[int(round(v * 20))]
        a = TAU * u
        r = curve(ARMR, s)
        drop = 0.012 * (1 - ease(-0.02, 0.30, s))               # the shoulder is round, not a knob on top
        elbow = 0.006 * math.exp(-((s - 0.65) / 0.06) ** 2) * max(0.0, math.cos(a))
        return arm_point(1, s, -math.sin(a) * r - drop, -math.cos(a) * (r + elbow))
    b.grid(arm, 14, 20, sk, cap0="flat")
    hand(b, sk)
    b.mirrored(first)
    # on the picture the outside of each leg hangs on the hips like cloth cut in one piece (an edge there showed as a line across the shorts); the
    # insides are pieces of their own, a side each: the light isn't the same left and right
    twin = (len(b.f) + fold) // 2 - fold                        # from a face to its mirrored one
    new = {}
    for n, f in enumerate(pants):
        i = n % 28
        for k, at in ((f, lambda q: q), (f + twin, lambda q: 28 - q)):
            t = b.uv[f]
            col = [i, i, i + 1, i + 1]
            if i >= 14:
                t = [(edge[at(col[c])][0], edge[0][1] + t[c][1]) for c in range(4)]
            elif k != f:
                t = [(b.x + x, y) for x, y in t]
            new[k] = t if k == f else t[::-1]
    for k, t in new.items():
        b.uv[k] = t
    b.x += 3.0
    b.tie = "head"
    skull_(b, sk)
    ob = b.finish()
    bm = bmesh.new()                    # the shorts' legs sewn to the hips
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if abs(v.co.z - SPLIT) < 1e-4], dist=1e-4)
    bm.to_mesh(ob.data)
    bm.free()
    paint(ob, blush)
    return ob


def paint(ob, fn, name="Blush"):
    """A colour attribute (Vertex Paint mode shows it): white = all of it."""
    me = ob.data
    c = me.color_attributes.new(name, "FLOAT_COLOR", "POINT")
    a = np.ones((len(me.vertices), 4), np.float32)
    a[:, :3] = np.array([clamp(fn(v.co)) for v in me.vertices])[:, None]
    c.data.foreach_set("color", a.ravel())


def even(weight, n, lo=0.0, hi=1.0):
    """n + 1 places between lo and hi, closer together where weight() is big."""
    x = np.linspace(lo, hi, 400)
    w = np.array([weight(q) for q in x])
    c = np.concatenate([[0], np.cumsum((w[1:] + w[:-1]) / 2)])
    return np.interp(np.linspace(0, 1, n + 1), c / c[-1], x)


def skull_(b, sk):
    """Her head, finer round the nose and the cheeks, and the ears."""
    nu, nv = 42, 26
    U = even(lambda u: 1 + 2.6 * math.exp(-((u - 0.5) / 0.085) ** 2), nu)
    V = even(lambda v: 1 + 1.7 * math.exp(-((v - 0.585) / 0.10) ** 2), nv, 0.010, 0.985)

    def fn(u, v):
        a, e = TAU * U[int(round(u * nu))], math.pi * V[int(round(v * nv))]
        return head(Vector((-math.sin(a) * math.sin(e), math.cos(a) * math.sin(e), math.cos(e))))
    b.grid(fn, nu, nv, sk, cap0="flat", cap1="flat")
    for s in (-1, 1):
        def ear(d, p, s=s):
            dent = 0.010 * math.exp(-((d.y + 0.55) / 0.35) ** 2 - ((d.z - 0.05) / 0.45) ** 2) * ease(0.0, 0.5, s * d.x + 0.3)
            return p - d * dent
        b.ball(HEAD + Vector((s * 0.150, 0.014, -0.014)), (0.021, 0.030, 0.040), sk, 10, 6, shape=ear)


SPLIT = -1.04                       # where the shorts become two legs
LEG = [(-0.95, 0.150, 0.165), (-1.15, 0.158, 0.168), (-1.45, 0.131, 0.141), (-1.78, 0.103, 0.111), (-1.92, 0.099, 0.107), (-2.08, 0.099, 0.106),
       (-2.28, 0.097, 0.106), (-2.50, 0.075, 0.081), (-2.70, 0.058, 0.063), (-2.84, 0.056, 0.062)]


def leg_at(z, a, out=0.0):
    rx, ry = (curve([(-q[0], q[k]) for q in LEG], -z) for k in (1, 2))
    cx = curve([(0.95, 0.185), (1.2, 0.20), (1.92, 0.25), (2.85, 0.25)], -z)
    cy = curve([(0.95, 0.01), (1.5, -0.004), (1.92, 0.0), (2.25, 0.024), (2.6, 0.016), (2.85, 0.015)], -z)
    knee = 0.006 * math.exp(-((z + 1.90) / 0.07) ** 2) * max(0.0, -math.cos(a)) ** 2
    return Vector((cx - math.sin(a) * (rx + out), cy + math.cos(a) * (ry + out + knee), z))


def legs(b, sk, short):
    b.grid(lambda u, v: leg_at(lerp(-1.27, -2.64, v), TAU * u), 14, 16, sk)

    def pant(u, v):                                             # half of the hips above, a leg's own round below
        z = lerp(SPLIT, -1.335, v)
        a = TAU * u
        w, d, y = torso(z)
        w, d = w + 0.020, d + 0.020
        fx, fy = -math.sin(a), math.cos(a)
        k = 2 / 2.3
        half = Vector((abs(fx) ** k * w if fx > 0 else 0.0, math.copysign(abs(fy) ** k, fy) * d + y, z))
        t = ease(0.18, 1.0, v)
        return half.lerp(leg_at(z, a, 0.030), t)
    start = len(b.f)
    b.grid(pant, 28, 7, short, cap1="in")
    return range(start, len(b.f))


def shoe(b):
    """A white ankle sock and a plain round slip-on shoe."""
    sock = material("White sock", "#F6F3EE", rough=0.9)
    red = material("Shoe", "#D2706F", rough=0.7, spec=0.3)
    sole = material("Rubber", "#F1E9DF", rough=0.7)
    start = len(b.v)

    def fold(u, v):                                             # the sock, folded over at the top
        z = lerp(-2.600, -2.90, v)
        cuff = 0.012 * ease(0.0, 0.07, v) * (1 - ease(0.25, 0.29, v))
        return leg_at(z, TAU * u, 0.006 + cuff)
    b.grid(fold, 16, 9, sock, cap0="in")

    def print_(a, grow=0.0):
        """The shoe's outline on the floor: a round heel, wider and round at the toes."""
        fx, fy = -math.sin(a), math.cos(a)
        y = fy * ((0.082 if fy > 0 else 0.232) + grow)
        w = (0.082 + 0.012 * ease(0.02, -0.12, y) + grow) * abs(fx) ** 0.86
        return Vector((0.25 + math.copysign(w, fx), 0.018 + y, 0))

    def mouth(a):
        """The shoe's opening round the ankle."""
        fx, fy = -math.sin(a), math.cos(a)
        return Vector((0.25 + fx * 0.071, 0.014 + fy * (0.072 if fy > 0 else 0.088), -2.866 - 0.016 * max(0.0, -fy) + 0.008 * max(0.0, fy)))

    def upper(u, v):
        a = TAU * u
        rim = mouth(a)
        low = print_(a)
        e = v * math.pi / 2                                     # from the opening over the foot, round, down to the sole
        out, down = math.sin(e) ** 0.62, 1 - math.cos(e) ** 0.95
        p = rim.lerp(low, out)
        p.z = lerp(rim.z, -2.972, down)
        return p
    b.grid(upper, 20, 7, red)
    b.tube([mouth(TAU * i / 20) for i in range(20)], 0.0085, red, 4, closed=True, up=(0, 0, 1))
    b.grid(lambda u, v: print_(TAU * u, 0.006) + Vector((0, 0, lerp(-2.966, -3.0, v))), 20, 2, sole, cap0="flat", cap1="flat")
    c, n = math.cos(math.radians(15)), math.sin(math.radians(15))           # the toes a little out
    for i in range(start, len(b.v)):
        p = b.v[i]
        if p.z < -2.70:
            x, y, k = p.x - 0.25, p.y - 0.015, ease(-2.70, -2.84, p.z)
            b.v[i] = Vector((0.25 + lerp(x, x * c - y * n, k), 0.015 + lerp(y, x * n + y * c, k), p.z))


def hand(b, sk):
    """A small soft hand, a little curled as a hand hangs, its back half toward the viewer: a palm, four fingers, a thumb."""
    turn = math.radians(52)
    c, s = math.cos(turn), math.sin(turn)

    def at(along, across, back):
        """along the arm from the wrist; across: toward the thumb; back: out of the back of the hand."""
        return arm_point(1, 1.215 + along, back * c - across * s, back * s + across * c)
    curl = lambda x: -1.5 * max(0.0, x - 0.02) ** 2 * 1.6       # the fingers bend toward the palm

    def palm(u, v):
        x = lerp(-0.02, 0.112, v)
        a = TAU * u
        w = curve([(-0.02, 0.029), (0.02, 0.0375), (0.045, 0.045), (0.085, 0.047), (0.105, 0.040), (0.112, 0.030)], x)
        t = curve([(-0.02, 0.029), (0.02, 0.0325), (0.045, 0.0265), (0.085, 0.021), (0.105, 0.015), (0.112, 0.008)], x)
        k = 2 / 2.4
        cx, cy = math.sin(a), math.cos(a)
        return at(x, math.copysign(abs(cx) ** k, cx) * w, math.copysign(abs(cy) ** k, cy) * t + curl(x))
    b.grid(palm, 14, 7, sk, cap1="flat")
    for i, (off, L) in enumerate(((0.0345, 0.080), (0.0120, 0.090), (-0.0110, 0.084), (-0.0330, 0.066))):
        spread = off * 0.35
        pts = []
        for k in range(6):
            t = k / 5
            x = 0.080 + (L + 0.020) * t
            pts.append(at(x, off * 0.98 + spread * t, curl(x) - 0.010 * t * t))
        b.tube(pts, lambda t: 0.0128 * (1 - 0.16 * t) * (1 if t < 0.85 else 0.66), sk, 6)
    pts = [at(0.012, 0.022, 0.0), at(0.040, 0.046, -0.004), at(0.070, 0.064, -0.010), at(0.096, 0.071, -0.017), at(0.108, 0.072, -0.020)]
    b.tube(pts, [0.017, 0.0165, 0.0150, 0.0135, 0.0085], sk, 6)


# ------------------------------------------------------------------------------------------------ the face

EX, EZ = 0.0645, -0.002             # where an eye is


def _mats():
    return dict(ink=material("Eye", "#33211C", rough=0.45, spec=0.25), iris=material("Eye, brown", "#7C4A30", rough=0.5, spec=0.2),
                shine=material("Eye shine", "#FFFFFF", rough=0.4), brow=material("Brow", "#6B432F", rough=0.8))


def part(name, group):
    b = Piece("doll." + name, "head", "face of the doll")
    b.group = group
    return b


def done(b):
    ob = b.finish()
    ob["shows"] = b.group           # one of each group shows at a time ("eyes", "mouth")
    return ob


def brows(b, m, lift=0.0, arch=0.012, tilt=0.0):
    for s in (-1, 1):
        pts = [(s * lerp(0.040, 0.092, t), 0.0560 + lift + arch * math.sin(math.pi * lerp(0.17, 0.90, t)) + tilt * (0.5 - t)) for t in [i / 7 for i in range(8)]]
        stroke(b, pts, m["brow"], lambda t: 0.0044 * (0.45 + 0.65 * math.sin(math.pi * lerp(0.12, 0.92, t))), 0.001)


def eyes_open():
    m = _mats()
    b = part("eyes open", "eyes")
    for s in (-1, 1):
        decal(b, oval(s * EX, EZ, 0.0245, 0.0365, 20, k=2.15), m["ink"], 0.0016)
        decal(b, oval(s * EX, EZ - 0.0085, 0.0188, 0.0245, 16), m["iris"], 0.0030, 1)
        decal(b, oval(s * EX, EZ - 0.0010, 0.0132, 0.0190, 14), m["ink"], 0.0042, 1)
        decal(b, oval(s * EX - 0.0070, EZ + 0.0150, 0.0086, 0.0106, 12), m["shine"], 0.0056, 1)
        decal(b, oval(s * EX + 0.0080, EZ - 0.0175, 0.0040, 0.0050, 8), m["shine"], 0.0056, 1)
        # the lid's line, thicker toward its outer end, and two lashes
        lid = [(s * (EX + 0.0272 * math.cos(q)), EZ + 0.0060 + 0.0325 * math.sin(q)) for q in [math.radians(x) for x in range(158, 37, -15)]]
        lid += [(s * (EX + 0.0285), EZ + 0.0225), (s * (EX + 0.0335), EZ + 0.0215), (s * (EX + 0.0390), EZ + 0.0240)]
        stroke(b, lid, m["ink"], lambda t: 0.0050 * (0.35 + 0.85 * math.sin(math.pi * min(1, 0.06 + t * 0.78))) * (1 - 0.75 * ease(0.78, 1.0, t)), 0.002)
    brows(b, m)
    return done(b)


def eyes_shut():
    """A blink."""
    m = _mats()
    b = part("eyes shut", "eyes")
    for s in (-1, 1):
        lid = [(s * (EX + 0.0275 * math.cos(q)), EZ - 0.004 - 0.0150 * math.sin(q)) for q in [math.radians(x) for x in range(176, 3, -17)]]
        lid.append((s * (EX + 0.0370), EZ + 0.0010))
        stroke(b, lid, m["ink"], lambda t: 0.0050 * (0.4 + 0.7 * math.sin(math.pi * min(1, 0.08 + t * 0.80))), 0.002)
    brows(b, m, -0.003)
    return done(b)


def eyes_happy():
    """Laughing: two arches."""
    m = _mats()
    b = part("eyes happy", "eyes")
    for s in (-1, 1):
        lid = [(s * (EX + 0.0290 * math.cos(q)), EZ - 0.014 + 0.0270 * math.sin(q)) for q in [math.radians(x) for x in range(178, 1, -16)]]
        stroke(b, lid, m["ink"], lambda t: 0.0062 * (0.45 + 0.65 * math.sin(math.pi * lerp(0.05, 0.95, t))), 0.002)
    brows(b, m, 0.008, 0.014)
    return done(b)


LIP = "#B8494B"


def mouth_smile():
    b = part("mouth smile", "mouth")
    lip = material("Lips", LIP, rough=0.6, spec=0.25)
    pts = [(lerp(-0.031, 0.031, t), -0.107 + 0.0135 * abs(2 * t - 1) ** 2.1) for t in [i / 12 for i in range(13)]]
    stroke(b, pts, lip, lambda t: 0.0044 * (0.5 + 0.65 * math.sin(math.pi * lerp(0.04, 0.96, t))), 0.0008)
    return done(b)


def mouth_grin():
    """A laughing mouth: dark inside, the upper teeth, a tongue."""
    b = part("mouth grin", "mouth")
    dark = material("Mouth", "#7E2B31", rough=0.8, spec=0.1)
    teeth = material("Teeth", "#FFFAF2", rough=0.5)
    tongue = material("Tongue", "#E27C7C", rough=0.7)
    top = lambda x: -0.093 + 0.0045 * (x / 0.037) ** 2
    low = lambda x: top(x) - 0.0385 * max(0.0, 1 - abs(x / 0.037) ** 2.2) ** 0.62
    xs = [0.037 * math.sin(math.pi / 2 * (i / 9 * 2 - 1)) for i in range(10)]
    decal(b, [(x, top(x)) for x in xs] + [(x, low(x)) for x in xs[-2:0:-1]], dark, 0.0012, 2)
    xt = [0.0315 * math.sin(math.pi / 2 * (i / 7 * 2 - 1)) for i in range(8)]
    decal(b, [(x, top(x) - 0.0012) for x in xt] + [(x, top(x) - 0.0012 - 0.0110 * max(0.0, 1 - abs(x / 0.0315) ** 3) ** 0.5) for x in xt[-2:0:-1]], teeth, 0.0024, 1)
    xg = [0.0205 * math.sin(math.pi / 2 * (i / 7 * 2 - 1)) for i in range(8)]
    decal(b, [(x, -0.1185 + 0.0075 * max(0.0, 1 - (x / 0.0205) ** 2) ** 0.5) for x in xg] + [(x, max(low(x) + 0.0018, -0.1185 - 0.0125 * max(0.0, 1 - (x / 0.0205) ** 2) ** 0.5)) for x in xg[-2:0:-1]], tongue, 0.0024, 1)
    return done(b)


def mouth_oh():
    b = part("mouth oh", "mouth")
    decal(b, oval(0, -0.106, 0.0130, 0.0165, 16), material("Lips", LIP, rough=0.6, spec=0.25), 0.0012)
    decal(b, oval(0, -0.1065, 0.0092, 0.0122, 14), material("Mouth", "#7E2B31", rough=0.8, spec=0.1), 0.0024, 1)
    return done(b)


FACE = [eyes_open, eyes_shut, eyes_happy, mouth_smile, mouth_grin, mouth_oh]


def doll():
    return [body()] + [f() for f in FACE]


ALL = [doll]
