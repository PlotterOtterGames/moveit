"""Volejboll!'s people (2026-12-25): four on the court and seven pairs to play against, all of one plain build on one skeleton: shirt, shorts, bare
arms and legs, open hands (a ball is played with hands and forearms: they are what one has to see). They differ by hair, hats, skin and face.
MADE TO BE CHANGED BY HAND: this makes art/volley/players.blend once (never over one that is there, unless --again); from then on the .blend is the
original (README.md):

    art/volley/run.sh --players --export      what is in players.blend into the game (VolleyPlayers.fbx)
    art/volley/run.sh --players --preview     pictures of them (previews/) and their portraits for the screen (portraits/)

Metres, 1.50 m tall, the arms straight out, palms down: hips 0.66 up, shoulders 0.955, the head's middle 1.275 (VolleyFigure.cs has the same numbers)."""
import math
import os

import bpy
from mathutils import Matrix, Vector

import kit
from kit import Piece, U, WHITE, k
import boxers as b  # art/ring: the head's shape, the way hair is made

S = b.k_smooth
HERE = os.path.dirname(os.path.abspath(__file__))
BLEND = os.path.join(HERE, "players.blend")
FACES = os.path.join(kit.ART, "volley_faces.png")
HIP, SHOULDER, OUT, UPPER, FORE, HEAD, LEG, THIGH, SHIN, ANKLE = 0.66, 0.955, 0.136, 0.215, 0.205, 1.275, 0.078, 0.255, 0.250, 0.065
HEADS, HANDS = 0.90, 1.28

SKIN = dict(fair="#F9D0B0", light="#F0BC94", tan="#DDA276", brown="#A56C49", dark="#7E4F36")
HAIR = dict(black="#2B2527", brown="#5E3C2A", light="#A9713E", blond="#EBBE6B", red="#BE5A2E")
KIND = {("brown", 0): 0, ("brown", 1): 1, ("black", 0): 2, ("black", 1): 3, ("blond", 0): 4, ("blond", 1): 5, ("red", 1): 6, ("red", 0): 0, ("light", 0): 7, ("light", 1): 1}
SHORTS, TRIM = "#FFFFFF", "#FFFFFF"
# name, girl, skin, hair (piece, colour), what they wear on their head, the number's place on the sheet (tools/volley/faces.py NUMBERS)
PEOPLE = [
    ("You", 0, "light", "short", "brown", "cap", 0),
    ("Mate", 1, "fair", "tail", "blond", "band", 1),
    ("You2", 1, "tan", "buns", "brown", "visor", 3),
    ("Mate2", 0, "brown", "puff", "black", "band", 2),
    ("Drita", 1, "fair", "tail", "light", None, 4), ("Ilir", 0, "light", "side", "black", None, 5),
    ("Besa", 1, "light", "bob", "red", None, 6), ("Arben", 0, "tan", "short", "brown", "band", 7),
    ("Jona", 1, "brown", "buns", "black", None, 8), ("Luan", 0, "dark", "puff", "black", None, 9),
    ("Rina", 1, "tan", "long", "black", "visor", 10), ("Altin", 0, "fair", "bowl", "blond", None, 11),
    ("Dea", 1, "light", "long", "blond", "band", 12), ("Erion", 0, "tan", "short", "black", "bandana", 13),
    ("Kejsi", 1, "fair", "bob", "brown", "bucket", 14), ("Bledi", 0, "light", "short", "light", "visor", 15),
    ("Ana", 1, "tan", "tail", "black", "shades", 16), ("Driton", 0, "brown", "side", "black", "shades", 17),
    ("Umpire", 1, "light", "bob", "brown", "visor", None),
]


# ---- hair and hats (round a head whose middle is the origin, in the size of art/ring's; scaled with it)

def bob():
    p = Piece("bob")

    def edge(a):
        f = b.front(a, 1.12)
        return f * 0.098 + (1 - f) * (-0.045 - 0.02 * S(2.0, 2.8, abs(a)))
    b.shell(p, edge, lambda a, t: 0.032 + 0.020 * S(0.2, 0.9, t), lambda a: (1 - b.front(a, 1.12)) * 0.075, lambda a: 0.010 * (1 - b.front(a, 1.1)), cols=36, rows=7, down=2)
    return p.finish(sharp=70)


def bowl():
    p = Piece("bowl")

    def edge(a):
        f = b.front(a, 1.15)
        return f * 0.108 + (1 - f) * (-0.040 - 0.02 * S(2.0, 2.8, abs(a)))
    b.shell(p, edge, lambda a, t: 0.034 + 0.014 * S(0.2, 0.9, t), cols=36, rows=7)
    return p.finish(sharp=70)


def buns():
    p = Piece("buns")

    def edge(a):
        f = b.front(a, 1.12)
        return f * (0.142 - 0.045 * S(0.0, 0.95, abs(a))) + (1 - f) * (-0.02 - 0.05 * S(2.0, 2.9, abs(a)))
    b.shell(p, edge, lambda a, t: 0.022 + 0.014 * S(0.02, 0.5, abs(a)) * (1 - 0.5 * t), cols=36, rows=7)
    for s in (-1, 1):
        p.egg((s * 0.142, 0.200, -0.085), (0.070, 0.068, 0.068), WHITE, around=12, along=8)
    return p.finish(sharp=60)


def short():
    p = Piece("short")

    def edge(a):
        f = b.front(a, 1.25)
        side = S(1.0, 1.35, abs(a)) * S(2.15, 1.75, abs(a))
        return 0.128 * f + (1 - f) * (-0.075 + 0.085 * side) - 0.030 * S(2.3, 3.0, abs(a))
    b.shell(p, edge, lambda a, t: 0.030 + 0.030 * b.front(a, 1.3) * S(0.30, 0.85, t) - 0.012 * S(0.75, 1.0, t) * (1 - b.front(a, 1.2)), cols=36, rows=8)
    return p.finish(sharp=70)


def side():
    """Parted at the side, swept over."""
    p = Piece("side")

    def edge(a):
        f = b.front(a, 1.22)
        part = 0.150 - 0.050 * S(-0.75, 0.55, a)
        return f * part + (1 - f) * (-0.055 + 0.060 * S(1.0, 1.35, abs(a)) * S(2.15, 1.75, abs(a))) - 0.030 * S(2.3, 3.0, abs(a))
    b.shell(p, edge, lambda a, t: 0.026 + 0.034 * b.front(a, 1.35) * S(0.25, 0.8, t) * S(-1.0, 0.2, a) + 0.010 * (1 - t), cols=40, rows=8)
    return p.finish(sharp=70)


def long_():
    p = Piece("long")

    def edge(a):
        f = b.front(a, 1.02)
        return f * 0.112 + (1 - f) * -0.02
    b.shell(p, edge, lambda a, t: 0.028 + 0.016 * S(0.1, 0.8, t) * (1 - 0.4 * b.front(a, 0.9)), lambda a: (1 - b.front(a, 1.10)) * 0.200, lambda a: 0.020 * (1 - b.front(a, 1.1)), cols=40, rows=7, down=4)
    return p.finish(sharp=70)


def tail():
    """Drawn back into a high tail (it swings: the game hangs it on a bone of its own, "Tail")."""
    p = Piece("tail")

    def edge(a):
        f = b.front(a, 1.22)
        return f * 0.140 + (1 - f) * (-0.015 - 0.05 * S(2.0, 2.9, abs(a)))
    b.shell(p, edge, lambda a, t: 0.022, cols=36, rows=7)
    path = b.curve([(0, 0.150, -0.165), (0, 0.205, -0.235), (0, 0.170, -0.315), (0, 0.060, -0.345), (0, -0.065, -0.325), (0, -0.165, -0.275)], 11)
    n = len(path)
    p.tube(path, [0.032 + 0.046 * math.sin(math.pi * min(1, (i / (n - 1)) * 1.05) ** 0.8) if i < n - 1 else 0.006 for i in range(n)], WHITE, around=10)
    return p.finish(sharp=60)


def puff():
    p = Piece("puff")

    def edge(a):
        f = b.front(a, 1.10)
        return f * 0.118 + (1 - f) * (-0.065 - 0.03 * S(2.0, 2.9, abs(a)))
    # (soft clumps, not a helmet)
    b.shell(p, edge, lambda a, t: 0.084 - 0.028 * S(0.75, 1.0, t) - 0.018 * b.front(a, 1.1) * t + 0.011 * math.sin(6 * a + 5 * t) * math.sin(3.2 * math.pi * t + 0.6) * S(0.05, 0.25, t), cols=42, rows=11)
    return p.finish(sharp=70)


def pressed(ob):
    """Under a hat: what's above its edge lies flat on the head."""
    for v in ob.data.vertices:
        t = S(0.035, 0.085, v.co.z)
        v.co *= 1 - 0.135 * t
    return ob


HAIRS = dict(short=short, side=side, long=long_, tail=tail, puff=puff, bowl=bowl, buns=buns, bob=bob)


def ring_at(y, grow, n=36):
    """Round the head at a height, that far off it."""
    return [b.head_point(2 * math.pi * j / n, b.v_at(y(2 * math.pi * j / n - (2 * math.pi if j > n / 2 else 0)) if callable(y) else y), grow) for j in range(n)]


def headband(grow=0.034):
    """A ribbon round the hair."""
    p = Piece("band")
    lo = lambda a: 0.080 - 0.030 * S(0.8, 2.6, abs(a))
    rows = [ring_at(lambda a: lo(a) - 0.002, grow - 0.012), ring_at(lo, grow), ring_at(lambda a: lo(a) + 0.036, grow + 0.001), ring_at(lambda a: lo(a) + 0.038, grow - 0.014)]
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((q.x, q.y, 0)))
    return [(p.finish(sharp=50), "Team")]


def brim(p, width, out, y, tilt, spread=1.05, thick=0.010, n=16):
    """A peak: from the band out over the face."""
    top, under = [], []
    for i in range(4):
        t = i / 3
        row = []
        for j in range(n + 1):
            a = -spread + 2 * spread * j / n
            x0, y0, z0 = b.head_point(a, b.v_at(y), width)
            reach = out * math.cos(a / spread * math.pi / 2) ** 0.55
            d = Vector((math.sin(a) * 0.55, 0, 1)).normalized()
            row.append((x0 + d.x * reach * t, y0 - tilt * reach * t - 0.05 * reach * abs(a) * t, z0 + d.z * reach * t))
        top.append(row)
        under.append([(x, yy - thick, z) for x, yy, z in row])
    p.grid(top, WHITE, out=(0, y - 1, 0.1))
    p.grid(under, WHITE, out=(0, y + 1, 0.1))
    p.grid([top[-1], under[-1]], WHITE, out=(0, y, 0))


def cap():
    """A cap, its peak ahead; seen from behind most of the time: a seam, the gap over its strap."""
    p = Piece("cap")
    edge = lambda a: 0.085 - 0.040 * S(0.9, 2.4, abs(a))
    b.shell(p, edge, lambda a, t: 0.046 - 0.004 * t, cols=36, rows=8)
    crown = p.finish(sharp=60)
    q = Piece("peak")
    brim(q, 0.040, 0.150, 0.088, 0.16)
    q.egg((0, 0.268, 0.0), (0.020, 0.012, 0.020), WHITE, around=10, along=6)
    return [(crown, "Team"), (q.finish(sharp=50), "Team Dark")]


def visor():
    p = Piece("visor")
    rows = [ring_at(0.066, 0.030), ring_at(0.068, 0.050), ring_at(0.108, 0.052), ring_at(0.110, 0.030)]
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((q.x, q.y, 0)))
    q = Piece("peak")
    brim(q, 0.044, 0.150, 0.086, 0.16)
    return [(p.finish(sharp=50), "Trim"), (q.finish(sharp=50), "Team")]


def bucket():
    p = Piece("bucket")
    b.shell(p, lambda a: 0.075, lambda a, t: 0.052, cols=36, rows=8)
    q = Piece("rim")
    rows = [ring_at(0.080, 0.050), ring_at(0.062, 0.085), ring_at(0.030, 0.125), ring_at(0.022, 0.122), ring_at(0.060, 0.070), ring_at(0.076, 0.040)]
    q.grid(rows, WHITE, around=True, out=lambda m: Vector((0, 0, 1)) if m.z > 0.05 else Vector((m.x, m.y, 0)))
    return [(p.finish(sharp=60), "Hat"), (q.finish(sharp=60), "Hat")]


def bandana():
    p = Piece("bandana")
    b.shell(p, lambda a: 0.098 - 0.075 * S(0.8, 2.6, abs(a)), lambda a, t: 0.040, cols=36, rows=8)
    for s in (-1, 1):
        p.egg((s * 0.030, 0.020, -0.246), (0.034, 0.020, 0.016), WHITE, Matrix.Rotation(s * 0.5, 3, "Z"), around=9, along=6)
    return [(p.finish(sharp=60), "Team")]


def shades():
    """Sunglasses, worn."""
    p = Piece("shades")
    for s in (-1, 1):
        rows = []
        for i in range(5):
            v = (i / 4) * 2 - 1
            half = 0.052 * (1 - abs(v) ** 3) ** 0.4 if abs(v) < 1 else 0.030
            rows.append([b.head_point((s * 0.076 + half * (j / 6 * 2 - 1)) / 0.195, b.v_at(0.004 + 0.034 * v), 0.013) for j in range(7)])
        p.grid(rows, WHITE, out=(0, 0, 0))
    q = Piece("frame")
    for s in (-1, 1):
        pts = [b.head_point(s * a, b.v_at(0.016), 0.012) for a in (0.66, 0.9, 1.15, 1.4, 1.62)]
        q.tube(pts, 0.0065, WHITE, around=6)
    q.tube([b.head_point(a, b.v_at(0.012), 0.013) for a in (-0.16, 0, 0.16)], 0.0065, WHITE, around=6)
    return [(p.finish(sharp=40), "Lens"), (q.finish(), "Lens")]


HATS = dict(cap=cap, visor=visor, bucket=bucket, bandana=bandana, shades=shades, band=headband)


# ---- the body

def loft(p, prof, n, at=(0, 0), out=None):
    """Round about an upright line: (height, half width, half depth[, how far ahead])."""
    rows = [[(at[0] + q[1] * math.cos(2 * math.pi * j / n), q[0], at[1] + (q[3] if len(q) > 3 else 0) + q[2] * math.sin(2 * math.pi * j / n)) for j in range(n)] for q in prof]
    mid = U((at[0], 0, at[1]))
    p.grid(rows, WHITE, around=True, out=out or (lambda q: Vector((q.x - mid.x, q.y - mid.y, 0.0))))


def shirt():
    p = Piece("shirt")
    h = HIP
    loft(p, [(h - 0.062, 0.118, 0.086), (h - 0.066, 0.143, 0.104), (h - 0.03, 0.142, 0.103), (h + 0.04, 0.134, 0.097), (h + 0.11, 0.133, 0.096), (h + 0.19, 0.140, 0.099), (h + 0.245, 0.143, 0.098), (h + 0.280, 0.139, 0.093), (h + 0.310, 0.124, 0.085), (h + 0.332, 0.100, 0.075), (h + 0.342, 0.078, 0.064)], 24)
    return p.finish(sharp=60)


def collar():
    p = Piece("collar")
    h = HIP
    loft(p, [(h + 0.333, 0.090, 0.071), (h + 0.349, 0.082, 0.067), (h + 0.345, 0.070, 0.056)], 24)
    return p.finish(sharp=60)


def neck():
    p = Piece("neck")
    h = HIP
    loft(p, [(h + 0.325, 0.078, 0.062), (h + 0.352, 0.060, 0.052), (h + 0.38, 0.047, 0.045), (h + 0.44, 0.046, 0.045)], 14)
    return p.finish()


def back_number():
    """A patch on the shirt's back for the number (its colour is the shirt's, the picture is over it)."""
    p = Piece("number")
    n, m = 8, 5
    rows, uvs = [], []
    for i in range(m + 1):
        y = HIP + 0.045 + 0.205 * i / m
        w, d = 0.1345 + 0.004 * S(0.1, 0.2, y - HIP), 0.0975 + 0.003 * S(0.1, 0.2, y - HIP)
        row = []
        for j in range(n + 1):
            a = math.radians(-46 + 92 * j / n)
            row.append((math.sin(a) * (w + 0.0025), y, -math.cos(a) * (d + 0.0025)))
        rows.append(row)
    p.grid(rows, WHITE, uv=lambda i, j: (j / n, i / m), out=(0, HIP + 0.15, 0))
    return p.finish()


def arm(s):
    """Shoulder to wrist in one: a rounded shoulder, a little muscle, a thin wrist."""
    p = Piece("arm")
    prof = [(-0.070, 0.010), (-0.060, 0.028), (-0.035, 0.040), (0.0, 0.0455), (0.035, 0.0450), (0.080, 0.0405), (0.130, 0.0375), (0.175, 0.0345), (0.205, 0.0330), (0.235, 0.0335), (0.270, 0.0345), (0.310, 0.0315), (0.360, 0.0265), (0.405, 0.0240), (0.425, 0.0235)]
    rows = [[(s * (OUT + x), SHOULDER + r * math.sin(2 * math.pi * j / 12), r * math.cos(2 * math.pi * j / 12)) for j in range(12)] for x, r in prof]
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((0, q.y, q.z - SHOULDER)))
    return p.finish()


def hand(s):
    """An open mitten of a hand: palm down, the fingers out, a thumb ahead."""
    p = Piece("hand")
    x0 = OUT + UPPER + FORE
    prof = [(-0.014, 0.018, 0.0185), (0.010, 0.023, 0.0190), (0.035, 0.037, 0.0195), (0.060, 0.0405, 0.0185), (0.085, 0.0385, 0.0170), (0.108, 0.0325, 0.0150), (0.124, 0.021, 0.0110), (0.131, 0.004, 0.0030)]
    rows = [[(s * (x0 + x), SHOULDER - 0.10 * x * x / 0.13 + t * math.sin(2 * math.pi * j / 12), w * math.cos(2 * math.pi * j / 12)) for j in range(12)] for x, w, t in prof]
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((0, q.y, q.z - SHOULDER)))
    p.tube([(s * (x0 + 0.018), SHOULDER, 0.022), (s * (x0 + 0.040), SHOULDER - 0.002, 0.046), (s * (x0 + 0.064), SHOULDER - 0.004, 0.056), (s * (x0 + 0.078), SHOULDER - 0.006, 0.056)], [0.0155, 0.0150, 0.0135, 0.007], WHITE, around=9)
    ob = p.finish()
    wrist = U((s * x0, SHOULDER, 0))
    for v in ob.data.vertices:
        v.co = wrist + (v.co - wrist) * HANDS
    return ob


def shorts():
    """Seat and legs in one: each half goes round its own side of the body, below the crotch round its leg; where the halves meet there's no wall."""
    import bmesh
    h, n = HIP, 24
    p = Piece("shorts")
    # (height, the body's half width and depth there, how much it is a leg already)
    prof = [(h + 0.004, 0.124, 0.086, 0), (h - 0.020, 0.137, 0.099, 0), (h - 0.060, 0.146, 0.106, 0), (h - 0.100, 0.151, 0.109, 0), (h - 0.135, 0.153, 0.109, 0), (h - 0.158, 0.154, 0.108, 0.12), (h - 0.175, 0.155, 0.107, 0.45), (h - 0.195, 0.156, 0.105, 0.82), (h - 0.225, 0.160, 0.103, 1), (h - 0.266, 0.164, 0.102, 1)]
    for s in (-1, 1):
        rows = []
        for y, w, d, t in prof:
            row = []
            for j in range(n):
                u = 2 * math.pi * j / n
                body = (max(0.0, w * math.cos(u)), d * math.sin(u))
                r = w - LEG
                leg_ = (LEG + r * (0.98 if math.cos(u) < 0 else 1) * math.cos(u), d * math.sin(u))
                row.append((s * (body[0] * (1 - t) + max(0.0, leg_[0]) * t), y, body[1] * (1 - t) + leg_[1] * t))
            rows.append(row)
        p.grid(rows, WHITE, around=True, out=lambda q, s=s: Vector((q.x - U((s * LEG, 0, 0)).x, q.y, 0)))
    wall = [f for f in p.bm.faces if all(abs(v.co.x) < 0.0008 for v in f.verts)]
    bmesh.ops.delete(p.bm, geom=wall, context="FACES")
    bmesh.ops.remove_doubles(p.bm, verts=p.bm.verts[:], dist=0.0015)
    return p.finish(sharp=80)


def shorts_hem(s):
    p = Piece("hem")
    h = HIP
    loft(p, [(h - 0.254, 0.0865, 0.0945), (h - 0.284, 0.0885, 0.0965), (h - 0.287, 0.080, 0.088), (h - 0.240, 0.066, 0.074)], 16, (s * LEG, 0))
    return p.finish(sharp=60)


def leg(s):
    p = Piece("leg")
    loft(p, [(0.436, 0.046, 0.054, 0.002), (0.424, 0.0575, 0.064, 0.002), (0.40, 0.0585, 0.064, 0.003), (0.355, 0.052, 0.057, 0.005), (0.315, 0.0480, 0.052, 0.005), (0.275, 0.0475, 0.052, -0.002), (0.235, 0.0490, 0.055, -0.007), (0.190, 0.0460, 0.051, -0.007), (0.140, 0.0385, 0.042, -0.004),
             (0.095, 0.0330, 0.037, -0.004), (0.060, 0.0330, 0.038, -0.006), (0.040, 0.026, 0.030, -0.008)], 14, (s * LEG, 0))
    return p.finish()


def foot(s):
    """Bare: a heel, an instep, round toes."""
    p = Piece("foot")
    n = 14
    # along z from the heel: (z, half width, top, how far in)
    prof = [(-0.067, 0.0004, 0.030), (-0.066, 0.010, 0.036), (-0.060, 0.022, 0.050), (-0.040, 0.033, 0.066), (-0.010, 0.036, 0.074), (0.025, 0.038, 0.066), (0.065, 0.044, 0.050), (0.100, 0.047, 0.040), (0.130, 0.043, 0.034), (0.150, 0.030, 0.027), (0.157, 0.014, 0.019), (0.159, 0.0004, 0.014)]
    rows = []
    for z, w, top in prof:
        row = []
        for j in range(n):
            u = 2 * math.pi * j / n
            y = math.sin(u)
            row.append((s * (LEG + 0.004 + 0.06 * max(0, z)) + w * math.cos(u), max(0.0, top * 0.42 + (top * 0.58 if y > 0 else top * 0.62) * y), z))
        rows.append(row)
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((q.x - U((s * LEG, 0, 0)).x, 0, q.z - 0.02)), cap0=True, cap1=True)
    return p.finish()


def head():
    """The face's skin, its picture on it."""
    p = Piece("face")
    rows, cols = 15, 30
    grid = [[b.head_point(2 * math.pi * j / cols + math.pi, i / rows) for j in range(cols + 1)] for i in range(rows + 1)]

    def uv(i, j):
        a = 360 * j / cols - 180
        return max(0.0, min(1.0, 0.5 + a / 200)), (grid[i][j][1] - b.HEAD_LOW) / (b.HEAD_HIGH - b.HEAD_LOW)
    p.grid(grid, WHITE, uv=uv, out=(0, 0, 0))
    return p.finish()


def ears():
    p = Piece("ears")
    for s in (-1, 1):
        p.egg((s * 0.192, -0.012, -0.008), (0.026, 0.046, 0.030), WHITE, Matrix.Rotation(s * 0.25, 3, "Z"), around=9, along=6)
    p.egg((0, -0.045, 0.188), (0.020, 0.018, 0.022), WHITE, around=9, along=6)
    return p.finish()


# ---- what hangs on what (a corner's place, Unity's axes -> its bones)

def solid(bone):
    return lambda q: {bone: 1.0}


def two(a, c, t):
    t = max(0.0, min(1.0, t))
    return {a: 1 - t, c: t} if 0.001 < t < 0.999 else ({c: 1.0} if t >= 0.5 else {a: 1.0})


def on_head(ob):
    ob.data.transform(Matrix.Translation(U((0, HEAD, 0))) @ Matrix.Scale(HEADS, 4))
    return ob


def parts(who):
    _, _, _, hair, _, hat, _ = who
    chest = lambda q: two("Hips", "Chest", (q.y - HIP + 0.02) / 0.13)
    yield shirt(), "Team", chest
    yield collar(), "Trim", solid("Chest")
    if who[6] is not None:
        yield back_number(), "Team Number", chest
    yield neck(), "Skin", solid("Chest")
    yield on_head(head()), "Face", solid("Head")
    yield on_head(ears()), "Skin", solid("Head")
    swing = lambda q: two("Head", "Tail", S(-0.205, -0.245, (q.z)) if q.z < -0.19 else 0.0) if hair == "tail" else {"Head": 1.0}
    own = HAIRS[hair]()
    yield on_head(pressed(own) if hat in ("cap", "bucket", "bandana") else own), "Hair", swing
    if hat:
        for ob, stuff in HATS[hat]() if hat != "band" else headband({"puff": 0.092, "long": 0.048, "tail": 0.031, "short": 0.058, "buns": 0.040}.get(hair, 0.040)):
            yield on_head(ob), stuff, solid("Head")
    def seat(q):
        side = ".L" if q.x < 0 else ".R"
        down, off = S(HIP - 0.075, HIP - 0.20, q.y), S(0.0, 0.045, abs(q.x))
        t = down * (0.5 + 0.5 * off)
        return {"UpperLeg" + side: t, "Hips": 1 - t}
    yield shorts(), "Shorts", seat
    for s, side in ((-1, ".L"), (1, ".R")):
        reach = lambda q: abs(q.x) - OUT
        yield arm(s), "Skin", lambda q, side=side, reach=reach: two("UpperArm" + side, "LowerArm" + side, S(UPPER - 0.045, UPPER + 0.045, reach(q))) if reach(q) > 0.03 else two("Chest", "UpperArm" + side, S(-0.040, 0.030, reach(q)))
        yield hand(s), "Skin", solid("Hand" + side)
        yield shorts_hem(s), "Team", solid("UpperLeg" + side)
        yield leg(s), "Skin", lambda q, side=side: two("LowerLeg" + side, "UpperLeg" + side, S(0.27, 0.36, q.y)) if q.y > 0.12 else two("Foot" + side, "LowerLeg" + side, S(0.04, 0.09, q.y))
        yield foot(s), "Skin", solid("Foot" + side)


KNEE = HIP - 0.09 - THIGH
BONES = [("Hips", None, (0, HIP, 0), (0, HIP + 0.10, 0)), ("Chest", "Hips", (0, HIP + 0.10, 0), (0, SHOULDER + 0.06, 0)), ("Head", "Chest", (0, SHOULDER + 0.06, 0), (0, HEAD + 0.20, 0)),
         ("Tail", "Head", (0, HEAD + 0.16, -0.20), (0, HEAD - 0.12, -0.26))]
for s_, side_ in ((-1, ".L"), (1, ".R")):
    x = [OUT, OUT + UPPER, OUT + UPPER + FORE, OUT + UPPER + FORE + 0.12]
    BONES += [("UpperArm" + side_, "Chest", (s_ * x[0], SHOULDER, 0), (s_ * x[1], SHOULDER, 0)), ("LowerArm" + side_, "UpperArm" + side_, (s_ * x[1], SHOULDER, 0), (s_ * x[2], SHOULDER, 0)), ("Hand" + side_, "LowerArm" + side_, (s_ * x[2], SHOULDER, 0), (s_ * x[3], SHOULDER, 0)),
              ("UpperLeg" + side_, "Hips", (s_ * LEG, HIP - 0.09, 0), (s_ * LEG, KNEE, 0.004)), ("LowerLeg" + side_, "UpperLeg" + side_, (s_ * LEG, KNEE, 0.004), (s_ * LEG, ANKLE, 0)), ("Foot" + side_, "LowerLeg" + side_, (s_ * LEG, ANKLE, 0), (s_ * LEG, 0.02, 0.12))]


def material(name, colour, face=None):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    lin = (*k.linear(colour), 1.0)
    m.diffuse_color = lin
    nt = m.node_tree
    n = next(q for q in nt.nodes if q.type == "BSDF_PRINCIPLED")
    n.inputs["Base Color"].default_value = lin
    n.inputs["Roughness"].default_value = 0.55
    if face:      # (its picture over it, only to see it here)
        im = nt.nodes.new("ShaderNodeTexImage")
        im.image = bpy.data.images.load(FACES, check_existing=True)
        im.location = (-620, 200)
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.location = (-260, 260)
        mix.inputs[6].default_value = lin
        nt.links.new(im.outputs[1], mix.inputs[0])
        nt.links.new(im.outputs[0], mix.inputs[7])
        nt.links.new(mix.outputs[2], n.inputs["Base Color"])
    return m


def skeleton(name):
    a_ = bpy.data.armatures.new(name + " bones")
    ob = bpy.data.objects.new(name + " rig", a_)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, parent, a, c in BONES:
        e = a_.edit_bones.new(n)
        e.head, e.tail = U(a), U(c)
        if parent:
            e.parent = a_.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.show_in_front = True
    a_.display_type = "STICK"
    return ob


TEAM = {"You": "#F2564A", "Mate": "#F2564A", "You2": "#FFC02E", "Mate2": "#FFC02E"}


def person(who):
    name, girl, skin, hair, hair_c, hat, num = who
    team = TEAM.get(name, "#2F7FE8" if name != "Umpire" else "#FFFFFF")
    colours = {"Skin": SKIN[skin], "Face": SKIN[skin], "Hair": HAIR[hair_c], "Team": team, "Team Number": team, "Team Dark": team, "Trim": TRIM, "Shorts": SHORTS, "Hat": "#F6E3B4", "Lens": "#23242E"}
    if name == "Umpire":
        colours["Shorts"] = "#2B4577"
    row = KIND[(hair_c, girl)]
    made = []
    for ob, stuff, hangs in parts(who):
        ob.data.materials.clear()
        ob.data.materials.append(material(f"{name} {stuff}", colours[stuff], stuff in ("Face", "Team Number")))
        layer = ob.data.uv_layers["UVMap"]
        if stuff == "Face":
            for q in layer.data:
                q.uv = ((0.004 + q.uv[0] * 0.992) / 8, 1 - (row + 1 - (0.004 + q.uv[1] * 0.992)) / 8)
        elif stuff == "Team Number":
            for q in layer.data:
                q.uv = ((5 + num % 3 + 0.01 + q.uv[0] * 0.98) / 8, 1 - (num // 3 + 1 - (0.01 + q.uv[1] * 0.98)) / 8)
        for v in ob.data.vertices:
            for bone, much in hangs(kit.back(v.co)).items():
                if much > 0.001:
                    (ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)).add([v.index], much, "REPLACE")
        for extra in [a.name for a in ob.data.color_attributes]:
            ob.data.color_attributes.remove(ob.data.color_attributes[extra])
        if "UV2" in ob.data.uv_layers:
            ob.data.uv_layers.remove(ob.data.uv_layers["UV2"])
        made.append(ob)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in made:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.object.join()
    body = made[0]
    body.name = body.data.name = name
    rig = skeleton(name)
    body.parent = rig
    body.modifiers.new("Skeleton", "ARMATURE").object = rig
    return rig, body


SCRIPT = '''# Press the play button above (or Alt+P): everybody in this file goes into the game, each with a plainer twin for far away.
# Then switch to Unity: it takes them in by itself.
import bpy
path = bpy.path.abspath("//../../unity/MoveItGames/Assets/Games/Volley/Art/VolleyPlayers.fbx")
if bpy.context.object and bpy.context.object.mode != "OBJECT":
    bpy.ops.object.mode_set(mode="OBJECT")
twins = []
for o in list(bpy.data.objects):
    if o.type != "MESH" or not any(m.type == "ARMATURE" for m in o.modifiers):
        continue
    t = o.copy()
    t.data = o.data.copy()
    t.name = t.data.name = o.name + " Far"
    o.users_collection[0].objects.link(t)
    # (what they wear stays as it is: a hem keeps its line where one cloth lies on another)
    cloth = {i for i, m in enumerate(t.data.materials) if m and not any(w in m.name for w in ("Skin", "Face", "Hair"))}
    keep = t.vertex_groups.new(name="Keep")
    keep.add(sorted({v for f in t.data.polygons if f.material_index in cloth for v in f.vertices}), 1.0, "REPLACE")
    d = t.modifiers.new("Fewer", "DECIMATE")
    d.ratio = 0.45
    d.vertex_group, d.invert_vertex_group, d.vertex_group_factor = "Keep", True, 1000.0
    t.modifiers.move(len(t.modifiers) - 1, 0)
    twins.append(t)
deps = bpy.context.evaluated_depsgraph_get()
fewer = {}
for t in twins[:4]:
    m = t.evaluated_get(deps).data
    n = {}
    for f in m.polygons:
        k = m.materials[f.material_index].name.split(" ", 1)[1]
        n[k] = n.get(k, 0) + len(f.vertices) - 2
    fewer[t.name] = n
bpy.ops.export_scene.fbx(filepath=path, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=True, add_leaf_bones=False,
                         bake_anim=False, mesh_smooth_type="OFF", path_mode="STRIP", axis_forward="-Z", axis_up="Y")
for t in twins:
    bpy.data.objects.remove(t, do_unlink=True)
print("written:", path, fewer)
'''


def make():
    k.clear()
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    scene = bpy.context.scene
    for i, who in enumerate(PEOPLE):
        rig, body = person(who)
        c = bpy.data.collections.new(who[0])
        scene.collection.children.link(c)
        for o in (rig, body):
            scene.collection.objects.unlink(o)
            c.objects.link(o)
        rig.location = U(((i % 6 - 2.5) * 1.35, 0, -(i // 6) * 1.6))
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(48), 0, math.radians(-28))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cam.location, cam.rotation_euler = (0, -11, 3.4), (math.radians(78), 0, 0)
    scene.collection.objects.link(cam)
    scene.camera = cam
    bpy.data.texts.new("Export to Tundu").write(SCRIPT)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                area.spaces[0].shading.type = "MATERIAL"
    bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, relative_remap=True)
    print("made", BLEND, {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH"})


def shown():
    """Everybody drawn as the game does: the same light ball, their own colours."""
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        for slot in o.material_slots:
            m = slot.material
            if m is None or m.name.startswith("shown "):
                continue
            n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None)
            c = [v * (0.72 if "Dark" in m.name else 1) for v in n.inputs["Base Color"].default_value[:3]]
            hexa = "#" + "".join(f"{int(max(0, min(1, v * 12.92 if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055)) * 255 + 0.5):02X}" for v in c)
            kind = "skin" if "Skin" in m.name or "Face" in m.name else "hair" if "Hair" in m.name else "leather" if "Lens" in m.name else "cloth"
            slot.material = k.shine("shown " + m.name, kind, hexa, decal=FACES if "Face" in m.name or "Number" in m.name else None, tile=(1, 1, 0, 0))
        if "Col" not in o.data.color_attributes:
            col = o.data.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
            for q in col.data:
                q.color = (1, 1, 1, 1)


def pose(rig, arms):
    """For the pictures: the arms from straight out to wherever (degrees down, ahead, the elbow's bend)."""
    for side, s in ((".L", 1), (".R", -1)):
        down, ahead, bend = arms
        up, low = rig.pose.bones["UpperArm" + side], rig.pose.bones["LowerArm" + side]
        for q in (up, low):
            q.rotation_mode = "QUATERNION"
        rest = up.bone.matrix_local.to_3x3()
        world = Matrix.Rotation(math.radians(s * down), 3, "Y") if True else None
        up.rotation_quaternion = (rest.inverted() @ world @ rest).to_quaternion()


def main(flags):
    if not os.path.exists(BLEND) or "--again" in flags:
        make()
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    if "--export" in flags:
        exec(bpy.data.texts["Export to Tundu"].as_string() if "Export to Tundu" in bpy.data.texts else SCRIPT, {})
    if "--preview" in flags:
        shown()
        for name, *_ in PEOPLE:
            pose(bpy.data.objects[name + " rig"], (62, 0, 0))
        out = kit.PREVIEWS
        k.render(os.path.join(out, "players.png"), (0, 2.6, 11.0), (0, 0.80, -1.4), 21, (1700, 900), "#F2DDB0")
        k.render(os.path.join(out, "players_back.png"), (-1.6, 1.7, -8.6), (-1.6, 0.8, -3.2), 24, (1500, 640), "#F2DDB0")
        k.render(os.path.join(out, "player_near.png"), (-4.0, 1.25, 3.4), (-2.7, 0.80, 0), 28, (1200, 900), "#F2DDB0")
        os.makedirs(os.path.join(HERE, "portraits"), exist_ok=True)
        for o in bpy.data.objects:
            o.hide_render = True
        for name, *_ in PEOPLE:
            o = bpy.data.objects[name]
            o.hide_render = False
            at = kit.back(o.matrix_world.translation)
            k.render(os.path.join(HERE, "portraits", name.lower() + ".png"), (at.x, HEAD + 0.03, at.z + 6), (at.x, HEAD + 0.015, at.z), 5.0, (384, 384), clear=True)
            o.hide_render = True
