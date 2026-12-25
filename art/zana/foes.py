"""The mischief out of the wood (2026-12-25; what the user chose the night before): wood imps, snapping flowers, a young troll and the three great ones (moss, crystal, blossom), and the runes they all wear: a dark stone
in a golden ring with a sign shining on it. Unity coordinates, looking at z, feet at 0; low cages with their bones (`hangs`). Hide and Accent are coloured by the game (the sign's own colour), here they show one of them."""
import math

from mathutils import Matrix
from mathutils.noise import noise

import vk
from shapes import ROUND, SHARP, SIGNS, TAU, UP, V, Ball, blade, catmull, curve, hexa, limb, oval, petal, ringed, two
from vk import Cage, U, ease, mix

vk.COLOURS.update({
    "Folk Hide": hexa(mix(SIGNS["vee"], "#FFFFFF", 0.14)), "Folk Accent": "#FF8FBE", "Folk Ear": "#FFFFFF", "Folk Nose": "#F0707E", "Folk Muzzle": "#FFE9C6", "Folk Green": "#FFFFFF", "Folk Stone": "#FFFFFF", "Folk Claw": "#FFF0D0", "Folk Bloom": "#FFFFFF",
    "Foe White": "#FFFBE6", "Foe Pupil": "#1C1022", "Foe Glint": "#FFFFFF", "Foe Mouth": "#4A1230", "Foe Teeth": "#FFFBEA", "Foe Tongue": "#F0708C", "Troll Iris": "#FFC23A", "Rune Stone": "#2B2340", "Rune Gold": "#FFC24A", "Folk Crystal": "#FFFFFF",
})


class Shape(Ball):
    """Any round head: `fn(direction)` is its skin."""

    def __init__(self, at, fn, w, h):
        self.at, self.fn, self.w, self.h = V(at), fn, w, h

    def put(self, p, stuff, around=18, along=10, tag=None, paint=None):
        rows = []
        for i in range(along + 1):
            b = math.pi * i / along
            rows.append([tuple(self.at + self.fn(V((math.sin(TAU * j / around) * math.sin(b), math.cos(b), math.cos(TAU * j / around) * math.sin(b))))) for j in range(around if 0 < i < along else 1)])
        p.rows(rows, stuff, tag=tag, paint=paint)

    def on(self, x, y, off=0.0):
        d = V((x / self.w, y / self.h, 1.0))
        z = lambda: math.sqrt(max(0.04, 1 - min(0.96, d.x ** 2 + d.y ** 2)))
        d.z = z()
        for _ in range(20):
            q = self.fn(d.normalized())
            d.x += (x - q.x) / self.w * 0.7
            d.y += (y - q.y) / self.h * 0.7
            d.z = z()
        e = 0.02
        f = lambda a, b: self.fn((d + V((a, b, 0))).normalized())
        n = (f(e, 0) - f(-e, 0)).cross(f(0, e) - f(0, -e)).normalized()
        if n.z < 0:
            n = -n
        return self.at + self.fn(d.normalized()) + n * off, n


# ------------------------------------------------------------------------------------------------ their faces

def eye(F, p, at, r, s, iris, cross=0.35, tag="Head"):
    """A big round eye under a cross lid: s the side."""
    top = lambda x: r * min(math.sqrt(max(0.0, 1 - x * x)), 0.42 + cross * s * x)
    c = [math.cos(math.pi * i / 10) for i in range(11)]
    pts = [(x * r, top(x)) for x in c] + [(-x * r, -math.sqrt(max(0.0, 1 - x * x)) * r) for x in c[1:-1]]
    F.patch(p, [(x * 1.13, y * 1.13) for x, y in pts], at, "Foe Pupil", 0.002, 0.004, tag)
    F.patch(p, pts, at, "Foe White", 0.005, r * 0.20, tag)
    m = (at[0] - s * r * 0.14, at[1] - r * 0.12)
    F.patch(p, oval(r * 0.54, r * 0.54, 14), m, iris, 0.005 + r * 0.17, r * 0.06, tag)
    F.patch(p, oval(r * 0.25, r * 0.36, 10), m, "Foe Pupil", 0.005 + r * 0.24, r * 0.03, tag)
    F.patch(p, oval(r * 0.15, r * 0.15, 8), (m[0] - r * 0.20, m[1] + r * 0.17), "Foe Glint", 0.005 + r * 0.29, r * 0.02, tag)


def grin(F, p, at, w, h, teeth=5, tag="Head", tongue=True):
    """From ear to ear, a tooth at each corner."""
    up = lambda x: h * (0.55 * x * x - 0.10)
    dn = lambda x: up(x) - h * (1 - x * x) ** 0.6
    c = [math.cos(math.pi * i / 10) for i in range(11)]
    F.patch(p, [(x * w, up(x)) for x in c] + [(-x * w, dn(-x)) for x in c[1:-1]], at, "Foe Mouth", 0.002, 0.004, tag)
    if tongue:
        F.patch(p, oval(w * 0.36, h * 0.20, 10), (at[0], at[1] - h * 0.78), "Foe Tongue", 0.007, 0.003, tag)
    for i in range(teeth):
        x = -0.72 + 1.44 * i / (teeth - 1)
        end = i in (0, teeth - 1)
        a, L = 0.26 if end else 0.17, h * (0.62 if end else 0.34)
        F.patch(p, [(-w * a * 0.5, L * 0.5), (w * a * 0.5, L * 0.5), (w * a * 0.30, -L * 0.1), (0, -L * 0.5), (-w * a * 0.30, -L * 0.1)][::-1], (at[0] + x * w, at[1] + up(x) - L * 0.42), "Foe Teeth", 0.008, 0.003, tag)


# ------------------------------------------------------------------------------------------------ the hide's paint: white above, a cool shade below (times the sign's colour)

def shade(stuff, y0, y1, seed=0.0, dark="#7E76A8", top=0.0):
    def rule(q, n, i, j):
        k = mix(dark, "#FFFFFF", 0.10 + 0.90 * ease((q.y - y0) / (y1 - y0)))
        k = mix(k, dark, 0.30 * ease((noise(q * 9 + V((0, 0, seed))) - 0.12) / 0.25))
        return mix(k, dark, 0.35 * ease((-n.y - 0.2) / 0.7))
    return vk.over(stuff, rule)


def paw(p, at, d, across, r, stuff, paint, tag, n=3):
    d, across = V(d).normalized(), V(across).normalized()
    p.egg(tuple(at), (r * 1.05, r * 0.85, r * 1.05), stuff, around=8, along=6, paint=paint, tag=tag)
    for i in range(n):
        x = i - (n - 1) / 2
        a = V(at) + across * x * r * 0.72 + d * r * 0.5
        b = a + (d + across * x * 0.28).normalized() * r * 0.95
        p.tube([tuple(a), tuple(a.lerp(b, 0.6)), tuple(b)], [r * 0.40, r * 0.40, r * 0.28], stuff, 6, paint=paint, tag=tag)
        p.tube([tuple(b - (b - a) * 0.1), tuple(b + (b - a) * 0.70 - UP * r * 0.14)], [r * 0.26, r * 0.03], "Folk Claw", 6, tag=tag)


# ------------------------------------------------------------------------------------------------ the imp: bat ears, a crest of leaves, long arms, a grin

def imp(name="Imp"):
    p = Cage(name)
    sk = shade("Folk Hide", 0.02, 0.62)
    p.rows(ringed([(0.130, 0.050, 0.045, 0.00), (0.155, 0.110, 0.095, 0.00), (0.230, 0.142, 0.122, 0.012), (0.320, 0.138, 0.120, 0.020), (0.400, 0.110, 0.096, 0.022), (0.480, 0.070, 0.066, 0.030)], 14), "Folk Hide", tag="Body", paint=sk)

    def skull(d):
        t = max(0.0, -d.y)
        return V((d.x * 0.205 * (1 - 0.32 * t * t) * (1 + 0.06 * math.exp(-((d.y + 0.2) / 0.3) ** 2)), d.y * 0.150, d.z * 0.150 + 0.018 * math.exp(-((d.y + 0.35) / 0.3) ** 2) * (d.z > 0)))
    H = Shape((0, 0.600, 0.055), skull, 0.205, 0.150)
    H.put(p, "Folk Hide", 18, 10, "Head", shade("Folk Hide", 0.38, 0.66))
    H.patch(p, [(x, y * (1.0 if y > 0 else 0.86)) for x, y in oval(0.126, 0.066, 18)], (0, -0.066), "Folk Muzzle", 0.001, 0.006, "Head")
    for s in (-1, 1):
        L = ".L" if s < 0 else ".R"
        eye(H, p, (s * 0.088, 0.040), 0.057, s, "Folk Accent", 0.34)
        r = V((s * 0.165, 0.620, 0.020))                      # the ears, hollow, pink inside
        d = V((s * 0.90, 0.36, -0.10)).normalized()
        petal(p, [r - d * 0.03, r + d * 0.10, r + d * 0.23, r + d * 0.35 + UP * 0.05], V((s * 0.25, 0.1, 1)), 0.084, [(0, 0.55), (0.30, 1.0), (0.65, 0.66), (1, 0.03)], "Folk Hide", lambda t, x, f: mix("#FFFFFF", "#8F88B4", 0.4 * abs(x) + 0.3 * (not f)), "Ear" + L, cup=-0.38, thick=0.012, half=2)
        petal(p, [r + d * 0.02 + V((0, 0, 0.014)), r + d * 0.11 + V((0, 0, 0.020)), r + d * 0.22 + V((0, 0, 0.018)), r + d * 0.31 + UP * 0.030 + V((0, 0, 0.012))], V((s * 0.25, 0.1, 1)), 0.054, [(0, 0.45), (0.30, 1.0), (0.65, 0.66), (1, 0.03)], "Folk Ear", lambda t, x, f: mix("#FF8FA8", "#FFC2C6", t), "Ear" + L, cup=-0.38, thick=0.004, half=1)
        # long arms, paws with claws
        A = [V((s * 0.080, 0.425, 0.022)), V((s * 0.165, 0.405, 0.022)), V((s * 0.245, 0.310, 0.030)), V((s * 0.275, 0.190, 0.070))]
        P = limb(p, A, [(0, 0.036), (0.3, 0.036), (0.6, 0.030), (1, 0.034)], "Folk Hide", sk, 8, 2, "Arm" + L)
        paw(p, P[-1], P[-1] - P[-3] + V((0, 0, 0.03)), (1, 0, 0), 0.046, "Folk Hide", sk, "Hand" + L)
        limb(p, [V((s * 0.070, 0.185, 0.01)), V((s * 0.092, 0.110, 0.030)), V((s * 0.095, 0.040, 0.010))], [(0, 0.052), (0.5, 0.044), (1, 0.036)], "Folk Hide", sk, 8, 2, "Leg" + L)
        p.egg((s * 0.100, 0.030, 0.045), (0.052, 0.032, 0.078), "Folk Hide", around=10, along=6, paint=sk, tag="Leg" + L)
        for t in (-1, 0, 1):
            p.egg((s * 0.100 + t * 0.030, 0.026, 0.112 - 0.010 * abs(t)), (0.017, 0.015, 0.022), "Folk Claw", around=6, along=4, tag="Leg" + L)
    grin(H, p, (0, -0.068), 0.100, 0.058)
    p.egg((0, 0.588, 0.216), (0.030, 0.024, 0.028), "Folk Nose", around=8, along=6, tag="Head")
    for i in range(7):                                       # the crest: leaves of another colour, standing
        x = (i - 3) / 3
        q = V((x * 0.075, 0.735 - 0.020 * abs(x), 0.045 - 0.02 * abs(x)))
        d = V((x * 0.62, 1.0, -0.35 + 0.1 * (i % 2))).normalized()
        L = 0.185 - 0.045 * abs(x) + 0.02 * (i % 2)
        petal(p, [q - d * 0.03, q + d * L * 0.5, q + d * L - V((0, 0, 0.055))], V((x * 0.3, 0.3, 1)), 0.036, SHARP, "Folk Accent", lambda t, x, f: mix("#8078A8", "#FFFFFF", ease(t * 1.3)), "Crest", cup=0.4, thick=0.006, half=1)
    for i in range(9):                                       # a skirt of leaves
        a = TAU * i / 9
        o = V((math.cos(a), 0, math.sin(a)))
        petal(p, [V((o.x * 0.128, 0.235, o.z * 0.112 + 0.012)), V((o.x * 0.170, 0.160, o.z * 0.150 + 0.012)), V((o.x * 0.190, 0.080, o.z * 0.166 + 0.012))], lambda t, q, o=o: o + UP * 0.2, 0.054, SHARP, "Folk Green", two("#2C7A4A", "#86C850"), "Skirt", cup=0.3, thick=0.006, half=1)
    return p.finish(1)


def imp_bones():
    B = {"Body": ((0, 0.170, 0.01), (0, 0.440, 0.025), None), "Head": ((0, 0.470, 0.030), (0, 0.740, 0.050), "Body"), "Crest": ((0, 0.715, 0.040), (0, 0.900, 0.0), "Head"), "Rune": ((0, 0.292, 0.150), (0, 0.292, 0.250), "Body")}
    for s, L in ((-1, ".L"), (1, ".R")):
        B.update({"Ear" + L: ((s * 0.165, 0.620, 0.020), (s * 0.48, 0.79, 0.0), "Head"), "Arm" + L: ((s * 0.110, 0.420, 0.022), (s * 0.245, 0.310, 0.030), "Body"), "Hand" + L: ((s * 0.245, 0.310, 0.030), (s * 0.285, 0.130, 0.100), "Arm" + L),
                  "Leg" + L: ((s * 0.080, 0.180, 0.01), (s * 0.098, 0.03, 0.02), "Body")})
    return B


def imp_hangs(tag, q):
    if tag.startswith("Arm"):
        L = tag[-2:]
        k = ease((0.345 - q.y) / 0.07)
        return {"Arm" + L: 1 - k, "Hand" + L: k}
    if tag == "Skirt":
        return {"Body": 1.0}
    return {tag: 1.0}


# ------------------------------------------------------------------------------------------------ the snapper: a flower that bites; it walks on its roots or beats its leaves and flies

def snapper(name="Snapper"):
    p = Cage(name)
    green = vk.over("Folk Green", lambda q, n, i, j: mix(mix("#1E6A50", "#7FCB55", ease(q.y / 0.55)), "#D6F088", 0.35 * ease((n.y - 0.3) / 0.6)))
    limb(p, [V((0, 0.10, 0)), V((0.03, 0.22, -0.02)), V((-0.02, 0.36, -0.04)), V((0, 0.52, 0.0))], [(0, 0.075), (0.3, 0.052), (0.7, 0.044), (1, 0.060)], "Folk Green", green, 10, 3, "Stem")
    for i in range(6):                                       # roots
        a = TAU * (i + 0.25) / 6
        o = V((math.cos(a), 0, math.sin(a)))
        limb(p, [V((0, 0.13, 0)) + o * 0.02, V((0, 0.105, 0)) + o * 0.10, V((0, 0.035, 0)) + o * 0.16, V((0, 0.012, 0)) + o * 0.225 + V((-o.z, 0, o.x)) * 0.04], [(0, 0.045), (0.5, 0.032), (1, 0.007)], "Folk Green", green, 6, 2, "Root" + (".R" if o.x > 0 else ".L"))
    for s in (-1, 1):                                        # leaves for arms, or for wings
        petal(p, [V((s * 0.02, 0.32, 0)), V((s * 0.15, 0.385, 0.015)), V((s * 0.30, 0.385, 0.03)), V((s * 0.45, 0.290, 0.04))], V((0, 0.8, 0.6)), 0.092, SHARP, "Folk Green", two("#2C8A52", "#A8E060", None, "#D8F58A"), "Leaf" + (".L" if s < 0 else ".R"), cup=0.35, thick=0.008, half=2)
    c0, tilt = V((0, 0.650, 0.045)), Matrix.Rotation(math.radians(-10), 3, "X")
    for ring, (n, L, w, rear, dark, light) in enumerate(((9, 0.268, 0.086, -0.050, "#8C84B4", "#DAD6EA"), (9, 0.205, 0.072, -0.010, "#C9C4E0", "#FFFFFF"))):
        for i in range(n):
            a = TAU * (i + 0.5 * ring) / n
            o = V((math.cos(a), math.sin(a), 0))
            pts = [c0 + tilt @ (o * L * k + V((0, 0, rear + z))) for k, z in ((0.30, 0.00), (0.70, 0.030), (1.10, -0.040))]
            petal(p, pts, tilt @ V((0, 0, 1)), w, SHARP if ring == 0 else ROUND, "Folk Hide", two(dark, light), "Head", cup=0.35, thick=0.007, half=1, steps=2)
    F = Ball(c0, (0.152, 0.142, 0.095))
    F.egg(p, "Folk Hide", 16, 9, "Head", shade("Folk Hide", 0.46, 0.74))
    for s in (-1, 1):
        eye(F, p, (s * 0.062, 0.055), 0.042, s, "Folk Accent", 0.36)
    grin(F, p, (0, -0.030), 0.104, 0.080, 6)
    return p.finish(1)


def snapper_bones():
    B = {"Stem": ((0, 0.110, 0), (0, 0.480, -0.01), None), "Head": ((0, 0.500, -0.005), (0, 0.900, 0.03), "Stem"), "Rune": ((0, 0.315, 0.090), (0, 0.315, 0.190), "Stem")}
    for s, L in ((-1, ".L"), (1, ".R")):
        B.update({"Leaf" + L: ((s * 0.02, 0.325, 0), (s * 0.45, 0.30, 0.04), "Stem"), "Root" + L: ((s * 0.02, 0.135, 0), (s * 0.22, 0.02, 0), "Stem")})
    return B


def snapper_hangs(tag, q):
    if tag == "Stem":
        k = ease((q.y - 0.43) / 0.09)
        return {"Stem": 1 - k, "Head": k}
    return {tag: 1.0}


# ------------------------------------------------------------------------------------------------ the trolls

MOSS = dict(rock=[(0.0, "#4E4A78"), (0.45, "#8A84B0"), (1.0, "#D9D2E6")], patch="#5B5590", moss=("#2B8A5E", "#9ADB5E"), tuft=("#2B8A5E", "#B6EA6A"))
CRYSTAL = dict(rock=[(0.0, "#27386E"), (0.45, "#4E6FB4"), (1.0, "#A9CBEE")], patch="#33488C", moss=("#2F9FB8", "#9FF0E6"), tuft=("#4C6FE8", "#C8F4FF"))
BLOSSOM = dict(rock=[(0.0, "#7A4A4E"), (0.45, "#BC8A7C"), (1.0, "#F4DCC4")], patch="#9A635F", moss=("#D85C96", "#FFC0D2"), tuft=("#E0609A", "#FFD6DE"))


def stone(C, y0, y1, seed=0.0, mossy=0.55):
    def rule(q, n, i, j):
        c = vk.ramp(C["rock"], (q.y - y0) / (y1 - y0) + 0.10 * noise(q * 3 + V((0, 0, seed))))
        c = mix(c, C["patch"], 0.45 * ease((noise(q * 2.4 + V((0, 0, seed * 1.3))) - 0.10) / 0.25))
        k = ease((n.y - mossy + 0.25 * noise(V((q.x * 5, q.z * 5, seed)))) / 0.20)
        return mix(c, mix(*C["moss"], ease((n.y - 0.4) / 0.6)), k)
    return vk.over("Folk Stone", rule)


def rock(r, seed, amp=0.09, square=0.86):
    """A boulder's skin."""
    def fn(d):
        k = 1 + amp * (1.6 * noise(d * 1.7 + V((seed, seed * 2.0, 0))) + 0.5 * noise(d * 3.4 + V((0, seed, seed))))
        return V(tuple(math.copysign(abs(v) ** square, v) * a for v, a in zip(d, r))) * k
    return fn


def boulder(p, C, at, r, seed, tag, y0=None, y1=None, mossy=0.55, amp=0.09, around=12, along=8):
    S = Shape(at, rock(r, seed, amp), r[0], r[1])
    S.put(p, "Folk Stone", around, along, tag, stone(C, at[1] - r[1] if y0 is None else y0, at[1] + r[1] if y1 is None else y1, seed, mossy))
    return S


def bloom(p, at, n, r, colours, tag, heart="Rune Gold"):
    n = V(n).normalized()
    e1 = n.cross(V((0.1, 1, 0.2))).normalized()
    e2 = n.cross(e1)
    at = V(at)
    for i in range(5):
        o = e1 * math.cos(TAU * i / 5) + e2 * math.sin(TAU * i / 5)
        petal(p, [at + o * r * 0.10, at + o * r * 0.60 + n * r * 0.24, at + o * r + n * r * 0.10], n, r * 0.42, [(0, 0.35), (0.45, 0.95), (0.8, 1.0), (1, 0.35)], "Folk Bloom", two(*colours), tag, cup=0.25, thick=0.004, half=1)
    p.egg(tuple(at + n * r * 0.14), (r * 0.22,) * 3, heart, around=6, along=4, tag=tag)


def crystal(p, at, d, long, r, tag, colours=("#3C6CF0", "#C6F6FF")):
    d = V(d).normalized()
    e1 = d.cross(V((0.3, 0.2, 1))).normalized()
    e2 = d.cross(e1)
    at = V(at)
    ring = lambda t, k: [tuple(at + d * long * t + (e1 * math.cos(TAU * j / 6) + e2 * math.sin(TAU * j / 6)) * r * k) for j in range(6)]
    f = p.rows([ring(-0.12, 0.70), ring(0.18, 0.92), ring(0.68, 1.0), ring(1.0, 0.06)], "Folk Crystal", tag=tag, paint=vk.over("Folk Crystal", lambda q, n, i, j: mix(mix(colours[0], colours[1], i / 3), "#FFFFFF", 0.35 * (j % 2))))
    p.sharpen(f, 0.8)


def tufts(p, C, at, w, d, many, high, tag):
    for i in range(many):
        a = TAU * i / many
        x, z = math.cos(a) * w, math.sin(a) * d
        q = V(at) + V((x, -0.5 * w * abs(math.cos(a)), z))
        u = V((math.cos(a) * 0.6, 1, math.sin(a) * 0.5)).normalized()
        petal(p, [q - u * 0.03, q + u * high * 0.55, q + u * high + V((x * 0.15, 0, z * 0.2))], V((math.cos(a), 0.3, math.sin(a) + 0.6)), high * 0.22, SHARP, "Folk Green", two(*C["tuft"]), tag, cup=0.3, thick=0.007, half=1)


def troll(name, C, kind):
    """A great one: boulders grown over; what grows on it says which."""
    p = Cage(name)
    boulder(p, C, (0, 0.700, 0), (0.500, 0.420, 0.380), 1.3, "Body", around=26, along=16, amp=0.06)
    H = boulder(p, C, (0, 1.130, 0.060), (0.340, 0.250, 0.290), 4.1, "Head", mossy=0.62, around=24, along=14, amp=0.05)
    J = boulder(p, C, (0, 1.055, 0.235), (0.270, 0.120, 0.160), 6.0, "Head", 0.80, 1.30, 1.4, 0.04, 20, 10)
    for s in (-1, 1):
        L = ".L" if s < 0 else ".R"
        boulder(p, C, (s * 0.520, 0.960, 0.0), (0.225, 0.205, 0.215), 7 + s, "Arm" + L, around=18, along=11)
        boulder(p, C, (s * 0.660, 0.620, 0.070), (0.150, 0.200, 0.155), 9 + s, "Fore" + L, mossy=0.9, around=16, along=10)
        boulder(p, C, (s * 0.690, 0.300, 0.150), (0.215, 0.215, 0.210), 12 + s, "Fist" + L, mossy=0.75, around=18, along=11)
        boulder(p, C, (s * 0.235, 0.165, 0.030), (0.200, 0.195, 0.240), 15 + s, "Leg" + L, mossy=0.9, around=18, along=11)
        for i in range(3):
            boulder(p, C, (s * 0.690 + (i - 1) * 0.120, 0.130, 0.270), (0.062, 0.075, 0.080), 18 + i + s, "Fist" + L, mossy=1.4, amp=0.05, around=12, along=7)
        eye(H, p, (s * 0.118, 0.080), 0.064, s, "Troll Iris", 0.42)
        if kind == "moss":
            p.tube([(s * 0.225, 1.290, 0.02), (s * 0.330, 1.420, 0.0), (s * 0.400, 1.560, 0.0), (s * 0.390, 1.690, 0.02)], [0.074, 0.058, 0.038, 0.008], "Folk Claw", 8, tag="Head")
        elif kind == "crystal":
            for x, y, z, d, long, r in ((0.215, 1.300, 0.02, (0.75, 1.0, 0.0), 0.40, 0.070), (0.110, 1.345, -0.02, (0.25, 1.0, -0.1), 0.34, 0.058), (0.300, 1.235, -0.03, (1.2, 0.8, 0.0), 0.24, 0.048)):
                crystal(p, (s * x, y, z), (s * d[0], d[1], d[2]), long, r, "Head")
            for x, y, z, d, long, r in ((0.560, 1.120, -0.03, (0.45, 1.0, -0.1), 0.24, 0.055), (0.650, 1.070, 0.0, (1.0, 0.9, 0.1), 0.17, 0.042)):
                crystal(p, (s * x, y, z), (s * d[0], d[1], d[2]), long, r, "Arm" + L)
        else:                                                # branches in blossom
            P = catmull([V((s * 0.20, 1.29, 0.0)), V((s * 0.30, 1.43, 0.0)), V((s * 0.44, 1.52, 0.0)), V((s * 0.50, 1.66, 0.0))], 2)
            p.tube([tuple(q) for q in P], [curve([(0, 0.060), (0.6, 0.038), (1, 0.016)], i / (len(P) - 1)) for i in range(len(P))], "Folk Stone", 8, tag="Head", paint=vk.over("Folk Stone", lambda q, n, i, j: mix("#6B4038", "#A8705A", i / 6)))
            p.tube([(s * 0.38, 1.49, 0), (s * 0.35, 1.59, 0.02), (s * 0.30, 1.66, 0.02)], [0.030, 0.022, 0.010], "Folk Stone", 6, tag="Head", paint=vk.over("Folk Stone", lambda q, n, i, j: mix("#7C4E44", "#A8705A", i / 2)))
            for x, y, z, r in ((0.505, 1.670, 0.03, 0.085), (0.300, 1.665, 0.04, 0.075), (0.440, 1.545, 0.05, 0.080), (0.330, 1.450, 0.06, 0.070)):
                bloom(p, (s * x, y, z), (s * 0.15, 0.25, 1), r, ("#F0609A", "#FFD0DC"), "Head")
    grin(J, p, (0, 0.022), 0.185, 0.078, 6, tongue=False)
    if kind == "moss":
        tufts(p, C, (0, 1.375, 0.05), 0.20, 0.13, 12, 0.17, "Head")
        bloom(p, (0.17, 1.375, 0.16), (0.2, 0.7, 1), 0.075, ("#FFB52E", "#FFE9A0"), "Head", "Foe White")
    elif kind == "blossom":
        tufts(p, C, (0, 1.375, 0.05), 0.20, 0.13, 10, 0.12, "Head")
    return p.finish(1)


def troll_bones():
    B = {"Body": ((0, 0.40, 0), (0, 0.90, 0), None), "Head": ((0, 0.980, 0.05), (0, 1.330, 0.05), "Body"), "Rune": ((0, 0.690, 0.400), (0, 0.690, 0.500), "Body")}
    for s, L in ((-1, ".L"), (1, ".R")):
        B.update({"Arm" + L: ((s * 0.450, 0.990, 0), (s * 0.640, 0.760, 0.04), "Body"), "Fore" + L: ((s * 0.640, 0.780, 0.04), (s * 0.680, 0.450, 0.11), "Arm" + L), "Fist" + L: ((s * 0.680, 0.470, 0.11), (s * 0.690, 0.10, 0.20), "Fore" + L),
                  "Leg" + L: ((s * 0.235, 0.330, 0.0), (s * 0.235, 0.05, 0.05), "Body"), "Rune" + L: ((s * 0.530, 0.960, 0.225), (s * 0.530, 0.960, 0.32), "Arm" + L)})
    return B


def lump(name="Lump"):
    """A young troll: one boulder with arms and legs, a sprout on its head."""
    p = Cage(name)
    C = MOSS
    B = boulder(p, C, (0, 0.480, 0), (0.330, 0.350, 0.270), 3.3, "Body", 0.06, 0.86, 0.60, 0.05, 24, 14)
    for s in (-1, 1):
        L = ".L" if s < 0 else ".R"
        boulder(p, C, (s * 0.365, 0.520, 0.02), (0.110, 0.110, 0.110), 7 + s, "Arm" + L, mossy=0.7, around=14, along=8)
        boulder(p, C, (s * 0.425, 0.340, 0.06), (0.090, 0.120, 0.095), 9 + s, "Arm" + L, mossy=1.2, around=14, along=8)
        boulder(p, C, (s * 0.440, 0.190, 0.10), (0.120, 0.105, 0.120), 12 + s, "Fist" + L, mossy=0.8, around=14, along=8)
        boulder(p, C, (s * 0.165, 0.100, 0.03), (0.130, 0.110, 0.155), 15 + s, "Leg" + L, mossy=1.2, around=14, along=8)
        eye(B, p, (s * 0.098, 0.205), 0.060, s, "Troll Iris", 0.30, "Body")
    grin(B, p, (0, 0.085), 0.125, 0.052, 4, "Body")
    P = [(0.0, 0.80, 0.0), (0.02, 0.90, 0.01), (0.0, 0.98, 0.02)]
    p.tube(P, [0.026, 0.018, 0.012], "Folk Green", 6, tag="Crest", paint=vk.over("Folk Green", lambda q, n, i, j: mix("#2C8A52", "#8AD05A", i / 2)))
    for s in (-1, 1):
        petal(p, [V((0, 0.965, 0.02)), V((s * 0.09, 1.045, 0.03)), V((s * 0.20, 1.03, 0.03))], V((0, 0.6, 0.8)), 0.052, SHARP, "Folk Green", two("#3C9A56", "#B8EC6A"), "Crest", cup=0.35, thick=0.007, half=1)
    return p.finish(1)


def lump_bones():
    B = {"Body": ((0, 0.20, 0), (0, 0.78, 0), None), "Crest": ((0, 0.800, 0), (0, 1.0, 0.02), "Body"), "Rune": ((0, 0.335, 0.285), (0, 0.335, 0.385), "Body")}
    for s, L in ((-1, ".L"), (1, ".R")):
        B.update({"Arm" + L: ((s * 0.320, 0.540, 0.01), (s * 0.435, 0.260, 0.08), "Body"), "Fist" + L: ((s * 0.435, 0.265, 0.08), (s * 0.440, 0.09, 0.12), "Arm" + L), "Leg" + L: ((s * 0.165, 0.200, 0.0), (s * 0.165, 0.02, 0.03), "Body")})
    return B


# ------------------------------------------------------------------------------------------------ the runes: 1 wide from their middle, looking at z

def rune(sign):
    p = Cage("Rune " + sign)
    n = 28
    ring = lambda r, z: [(math.cos(TAU * j / n) * r, math.sin(TAU * j / n) * r, z) for j in range(n)]
    p.rows([ring(1.05, -0.16), ring(1.16, -0.02), ring(1.14, 0.10), ring(1.03, 0.15), ring(0.96, 0.07)], "Rune Gold", cap0=True, cap1=False, out=lambda m: U((0, 0, 1)) if False else m - U((0, 0, -0.05)))
    p.rows([ring(0.97, 0.06), ring(0.60, 0.10), [(0, 0, 0.115)]], "Rune Stone", cap0=False, cap1=False, out=lambda m: U((0, 0, 1)))
    if sign != "none":
        ink = "Rune Glint " + sign
        vk.COLOURS[ink] = hexa(mix(SIGNS[sign], "#FFFFFF", 0.58))
        s, w = 0.62, 0.225
        if sign == "ring":
            P = [(math.cos(TAU * i / 20) * 0.84 * s, math.sin(TAU * i / 20) * 0.84 * s, 0.10) for i in range(21)]
            p.tube(P, w, ink, 8, caps=False)
        else:
            Q = {"dash": [(-1, 0), (1, 0)], "bar": [(0, 1), (0, -1)], "vee": [(-0.85, 0.8), (0, -0.8), (0.85, 0.8)], "roof": [(-0.85, -0.8), (0, 0.8), (0.85, -0.8)], "bolt": [(0.45, 1.0), (-0.42, 0.02), (0.42, -0.02), (-0.45, -1.0)]}[sign]
            for (ax, ay), (bx, by) in zip(Q, Q[1:]):         # (what is made looks at us: its right is our left)
                a, b = V((-ax * s, ay * s, 0.10)), V((-bx * s, by * s, 0.10))
                d = (b - a).normalized()
                pts = [a - d * w * 0.95, a - d * w * 0.55, a, b, b + d * w * 0.55, b + d * w * 0.95]
                p.tube([tuple(q) for q in pts], [w * 0.25, w * 0.80, w, w, w * 0.80, w * 0.25], ink, 10)
    return p.finish(1)


MAKERS = {
    "Imp": (imp, imp_bones, imp_hangs), "Snapper": (snapper, snapper_bones, snapper_hangs), "Lump": (lump, lump_bones, lambda tag, q: {tag: 1.0}),
    "TrollMoss": (lambda: troll("TrollMoss", MOSS, "moss"), troll_bones, lambda tag, q: {tag: 1.0}), "TrollCrystal": (lambda: troll("TrollCrystal", CRYSTAL, "crystal"), troll_bones, lambda tag, q: {tag: 1.0}),
    "TrollBlossom": (lambda: troll("TrollBlossom", BLOSSOM, "blossom"), troll_bones, lambda tag, q: {tag: 1.0}),
}
RUNES = [*SIGNS, "none"]
