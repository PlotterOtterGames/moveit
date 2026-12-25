"""Everyone else in Zana!: the three kids with their golden horns and their mother, the small animals the wood's spell had turned into mischief (their own shape comes back with the last sign), and that mischief itself
(foes.py). Unity coordinates, looking at z, feet at 0. run.sh --make --folk puts them into folk.blend (the user's to change by hand)."""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.noise import noise

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402
from shapes import TAU, UP, Ball, blade, catmull, curve, lerp, oval  # noqa: E402
from vk import Cage, U, back, ease, mix  # noqa: E402
import foes  # noqa: E402

vk.COLOURS.update({
    "Fur": "#FFFFFF", "Folk Eye": "#241A2E", "Folk Glint": "#FFFFFF", "Folk Blush": "#FF9C8E", "Folk Line": "#4A2B2E", "Folk Snout": "#6B3B3A", "Hoof": "#6B4632", "Horn Gold": "#FFC23A", "Folk Leaf": "#6FB24A",
    "Beak": "#FFB02E", "Folk Tongue": "#FF8088", "Folk Mouth": "#6A2234", "Bug Black": "#2E2238", "Bug Wing": "#EAF6FF",
})


def limb(p, pts, r, stuff, around=12, paint=None, tag=None, per=4):
    """An arm or a leg along these points, its end round."""
    W = [Vector(q) for q in catmull([Vector(q) for q in pts], per)]
    k = len(W) - 1
    R = [curve([(i / (len(r) - 1), v) for i, v in enumerate(r)], i / k) for i in range(k + 1)]
    d, e = (W[-1] - W[-2]).normalized(), R[-1]
    for a in (28, 54, 74, 87):
        W.append(W[k] + d * e * math.sin(math.radians(a)))
        R.append(e * math.cos(math.radians(a)))
    p.tube([tuple(q) for q in W], R, stuff, around, paint=paint, tag=tag)


def fur(top, low, y0, y1, spots=None):
    """A coat: lighter above; spots: (colour, [(place, how big)...])."""
    def rule(q, n, i, j):
        c = mix(low, top, ease((q.y - y0) / max(1e-6, y1 - y0)) * 0.75 + 0.25 * max(0.0, n.y))
        for colour, places in spots or []:
            for at, r in places:
                d = (q - Vector(at)).length / r + 0.22 * noise(q * 18)
                c = mix(c, colour, 1 - ease((d - 0.82) / 0.30))
        return c
    return rule


# ------------------------------------------------------------------------------------------------ the kids and their mother

COATS = [("#FFFDF6", "#EBDAC2", "#C98A52"), ("#DE9E62", "#B87541", "#FFF4DF"), ("#8C6350", "#6B463A", "#F6E6CF")]


def kid(name="Kid", coat=0, big=1.0):
    """A baby goat: a soft white, caramel or cocoa coat with patches, floppy ears, little golden horns, a bell."""
    p = Cage(name)
    top, low, patch = COATS[coat]
    seed = [[((0.05, 0.27, -0.10), 0.085), ((-0.075, 0.42, 0.13), 0.060)], [((-0.05, 0.28, -0.05), 0.075), ((0.0, 0.14, 0.05), 0.085)], [((0.0, 0.15, 0.06), 0.09), ((0.07, 0.25, -0.13), 0.06)]][coat]
    f = fur(top, low, 0.02, 0.34, [(patch, seed)])
    # trunk, chest and neck in one piece, from the tail to the head
    R = [(-0.158, 0.205, 0.030, 0.034), (-0.142, 0.208, 0.068, 0.070), (-0.090, 0.206, 0.091, 0.088), (-0.030, 0.204, 0.092, 0.086), (0.025, 0.212, 0.084, 0.084), (0.066, 0.238, 0.068, 0.080), (0.090, 0.285, 0.052, 0.060), (0.100, 0.330, 0.046, 0.050)]
    rows = []
    for i, (z, y, w, h) in enumerate(R):
        lean = ease((i - 4) / 3) * 1.15
        rows.append([(math.cos(TAU * (j + 0.5) / 12) * w, y + math.sin(TAU * (j + 0.5) / 12) * h * math.cos(lean), z - math.sin(TAU * (j + 0.5) / 12) * h * math.sin(lean)) for j in range(12)])
    p.rows(rows, "Fur", tag="Body", paint=f)
    H = Ball((0, 0.392, 0.118), (0.092, 0.086, 0.090))
    H.egg(p, "Fur", 14, 10, "Head", f)
    M = Ball((0, 0.362, 0.188), (0.050, 0.040, 0.044))
    M.egg(p, "Fur", 12, 8, "Head", lambda q, n, i, j: mix("#F2DCC0", "#FFF6E6", 0.5 + 0.5 * n.y))
    M.patch(p, [(x, y * (1.0 if y > 0 else 1.3)) for x, y in oval(0.0165, 0.0095, 12)], (0, 0.016), "Folk Snout", 0.002, 0.004, "Head")
    M.line(p, [(-0.020, -0.004), (-0.011, -0.012), (0.0, -0.006), (0.011, -0.012), (0.020, -0.004)], 0.0032, "Folk Line", tag="Head")
    H.eyes(p, 0.042, 0.008, 0.0175, 0.0240, "Head")
    H.cheeks(p, 0.062, -0.026, 0.0135, 0.0095, "Head")
    for s in (-1, 1):
        L = ".L" if s < 0 else ".R"
        # the ears hang out and down, pink inside
        r = Vector((s * 0.074, 0.416, 0.104))
        W = catmull([r, r + Vector((s * 0.040, 0.006, 0.004)), r + Vector((s * 0.078, -0.022, 0.008)), r + Vector((s * 0.096, -0.064, 0.008))], 2)
        k = len(W) - 1
        blade(p, W, Vector((s * 0.25, 0.55, 0.8)), [curve([(0, 0.013), (0.45, 0.027), (0.8, 0.021), (1, 0.004)], i / k) for i in range(k + 1)], [0.007] * k + [0.003], "Fur", 8, "Ear" + L, paint=lambda q, n, i, j: mix(f(q, n, i, j), "#F3A493", 0.55 * max(0.0, n.z)))
        # golden horns, curling back
        r = Vector((s * 0.031, 0.462, 0.112))
        W = catmull([r, r + Vector((s * 0.008, 0.030, -0.004)), r + Vector((s * 0.018, 0.054, -0.020)), r + Vector((s * 0.028, 0.066, -0.044))], 2)
        k = len(W) - 1
        p.tube([tuple(q) for q in W], [curve([(0, 0.0165), (0.6, 0.0110), (1, 0.0030)], i / k) * (1 + 0.07 * (i % 2)) for i in range(k + 1)], "Horn Gold", 8, tag="Head", paint=vk.over("Horn Gold", lambda q, n, i, j, k=k: mix("#E8921E", "#FFE27A", i / k)))
        # short straight legs with dark hooves
        for z, B in ((0.036, "Fore"), (-0.112, "Hind")):
            p.tube([(s * 0.050, 0.190, z), (s * 0.052, 0.120, z + 0.004), (s * 0.052, 0.060, z + 0.002), (s * 0.052, 0.022, z + 0.003)], [0.036, 0.0275, 0.0245, 0.0230], "Fur", 8, tag=B + L, paint=f)
            p.tube([(s * 0.052, 0.058, z + 0.002), (s * 0.052, 0.046, z + 0.003), (s * 0.052, 0.018, z + 0.004), (s * 0.052, 0.002, z + 0.006)], [0.0200, 0.0285, 0.0300, 0.0305], "Hoof", 8, tag=B + L)
    # a tuft between the horns, a tail that stands up
    for x, h, z in ((0.0, 0.044, 0.02), (-0.017, 0.032, 0.012), (0.017, 0.034, 0.014)):
        r = Vector((x, 0.468, 0.120))
        blade(p, [r, r + Vector((x * 0.4, h * 0.6, z * 0.6)), r + Vector((x * 0.9, h, z * 1.6))], Vector((0, 0.2, 1)), [0.014, 0.012, 0.002], [0.010, 0.008, 0.002], "Fur", 6, "Head", paint=lambda q, n, i, j: mix(low, top, 0.4 + 0.3 * i))
    blade(p, [(0, 0.232, -0.140), (0, 0.268, -0.166), (0, 0.300, -0.176), (0, 0.322, -0.168)], Vector((0, 0.5, -1)), [0.014, 0.021, 0.016, 0.003], [0.010, 0.010, 0.008, 0.003], "Fur", 8, "Tail", paint=f)
    # a leaf-green band with a bell
    n = 14
    c, d = Vector((0, 0.300, 0.094)), Vector((0, 0.86, 0.32)).normalized()
    u, w = Vector((1, 0, 0)), Vector((1, 0, 0)).cross(d)
    rows = [[tuple(c + d * a + (u * math.cos(TAU * j / n) * 0.0570 + w * math.sin(TAU * j / n) * 0.0600) * (1 + b)) for j in range(n)] for a, b in ((-0.010, -0.06), (-0.009, 0.05), (0.009, 0.05), (0.010, -0.06))]
    p.rows(rows, "Folk Leaf", tag="Body", cap0=False, cap1=False)
    p.egg((0, 0.262, 0.157), (0.0175, 0.0175, 0.0165), "Horn Gold", around=10, along=6, tag="Body", paint=vk.over("Horn Gold", lambda q, n, i, j: mix("#E8921E", "#FFE27A", 0.5 + 0.5 * n.y)))
    return p.finish(subdivide=1)


KID_BONES = {
    "Body": ((0, 0.20, -0.03), (0, 0.20, 0.07), None), "Head": ((0, 0.310, 0.092), (0, 0.42, 0.12), "Body"), "Tail": ((0, 0.235, -0.142), (0, 0.32, -0.17), "Body"),
    **{e + L: ((s * 0.074, 0.416, 0.104), (s * 0.16, 0.36, 0.11), "Head") for s, L in ((-1, ".L"), (1, ".R")) for e in ("Ear",)},
    **{b + L: ((s * 0.051, 0.175, z), (s * 0.052, 0.02, z), "Body") for s, L in ((-1, ".L"), (1, ".R")) for b, z in (("Fore", 0.036), ("Hind", -0.112))},
}


def kid_hangs(tag, q):
    if tag == "Body":
        k = ease((q.y - 0.275) / 0.05) * ease((q.z - 0.05) / 0.03)
        return {"Body": 1 - k, "Head": k}
    return {tag: 1.0}


def mother(name="Mother"):
    """Their mother: tall, snow white, great golden horns; the last night's shadow had her."""
    p = Cage(name)
    f = fur("#FFFFFF", "#E6D6C2", 0.05, 0.95)
    R = [(-0.36, 0.60, 0.06, 0.07), (-0.32, 0.61, 0.135, 0.15), (-0.20, 0.60, 0.175, 0.185), (-0.04, 0.59, 0.180, 0.190), (0.12, 0.60, 0.172, 0.195), (0.24, 0.655, 0.140, 0.180), (0.30, 0.76, 0.100, 0.125), (0.325, 0.87, 0.080, 0.098), (0.335, 0.95, 0.074, 0.085)]
    rows = []
    for i, (z, y, w, h) in enumerate(R):
        lean = ease((i - 4) / 3) * 1.2
        rows.append([(math.cos(TAU * (j + 0.5) / 14) * w, y + math.sin(TAU * (j + 0.5) / 14) * h * math.cos(lean), z - math.sin(TAU * (j + 0.5) / 14) * h * math.sin(lean)) for j in range(14)])
    p.rows(rows, "Fur", tag="Body", paint=f)
    H = Ball((0, 1.045, 0.365), (0.115, 0.118, 0.130))
    H.egg(p, "Fur", 14, 10, "Head", f)
    M = Ball((0, 0.985, 0.485), (0.064, 0.058, 0.078))
    M.egg(p, "Fur", 12, 8, "Head", lambda q, n, i, j: mix("#F2DCC0", "#FFF8EC", 0.5 + 0.5 * n.y))
    M.patch(p, oval(0.022, 0.013, 12), (0, 0.024), "Folk Snout", 0.002, 0.004, "Head")
    M.line(p, [(-0.026, -0.008), (-0.013, -0.018), (0.0, -0.010), (0.013, -0.018), (0.026, -0.008)], 0.0042, "Folk Line", tag="Head")
    H.eyes(p, 0.056, 0.006, 0.019, 0.028, "Head")
    H.cheeks(p, 0.080, -0.036, 0.016, 0.011, "Head")
    for s in (-1, 1):
        L = ".L" if s < 0 else ".R"
        r = Vector((s * 0.095, 1.085, 0.335))
        W = catmull([r, r + Vector((s * 0.06, 0.012, 0)), r + Vector((s * 0.12, -0.012, 0.01)), r + Vector((s * 0.16, -0.060, 0.01))], 2)
        k = len(W) - 1
        blade(p, W, Vector((s * 0.2, 0.5, 0.85)), [curve([(0, 0.018), (0.45, 0.036), (0.8, 0.026), (1, 0.004)], i / k) for i in range(k + 1)], [0.010] * k + [0.003], "Fur", 8, "Ear" + L, paint=lambda q, n, i, j: mix(f(q, n, i, j), "#F3A493", 0.55 * max(0.0, n.z)))
        r = Vector((s * 0.042, 1.140, 0.345))
        W = catmull([r, r + Vector((s * 0.035, 0.130, -0.02)), r + Vector((s * 0.105, 0.235, -0.10)), r + Vector((s * 0.190, 0.250, -0.22)), r + Vector((s * 0.235, 0.170, -0.30))], 4)
        k = len(W) - 1
        p.tube([tuple(q) for q in W], [curve([(0, 0.034), (0.6, 0.023), (1, 0.005)], i / k) * (1 + 0.09 * (i % 2)) for i in range(k + 1)], "Horn Gold", 8, tag="Head", paint=vk.over("Horn Gold", lambda q, n, i, j, k=k: mix("#E8921E", "#FFE98C", i / k)))
        for z, B in ((0.150, "Fore"), (-0.270, "Hind")):
            p.tube([(s * 0.095, 0.56, z), (s * 0.098, 0.36, z + 0.012), (s * 0.098, 0.20, z), (s * 0.098, 0.05, z + 0.004)], [0.075, 0.052, 0.042, 0.038], "Fur", 8, tag=B + L, paint=f)
            p.tube([(s * 0.098, 0.105, z + 0.004), (s * 0.098, 0.085, z + 0.006), (s * 0.098, 0.035, z + 0.008), (s * 0.098, 0.002, z + 0.012)], [0.032, 0.046, 0.050, 0.052], "Hoof", 8, tag=B + L)
    for x, h in ((0.0, -0.13), (-0.02, -0.09), (0.02, -0.095)):             # her beard
        r = Vector((x, 0.945, 0.470))
        blade(p, [r, r + Vector((x * 0.2, h * 0.5, 0.012)), r + Vector((0, h, 0.0))], Vector((0, 0, 1)), [0.018, 0.016, 0.002], [0.012, 0.010, 0.002], "Fur", 6, "Head", paint=lambda q, n, i, j: mix("#FFFFFF", "#E6D6C2", i / 2))
    blade(p, [(0, 0.66, -0.34), (0, 0.72, -0.40), (0, 0.79, -0.42), (0, 0.83, -0.40)], Vector((0, 0.5, -1)), [0.03, 0.042, 0.03, 0.005], [0.02, 0.02, 0.015, 0.005], "Fur", 8, "Tail", paint=f)
    return p.finish(subdivide=1)


MOTHER_BONES = {
    "Body": ((0, 0.60, -0.10), (0, 0.60, 0.15), None), "Head": ((0, 0.92, 0.33), (0, 1.15, 0.38), "Body"), "Tail": ((0, 0.67, -0.35), (0, 0.80, -0.42), "Body"),
    **{"Ear" + L: ((s * 0.095, 1.085, 0.335), (s * 0.24, 1.03, 0.345), "Head") for s, L in ((-1, ".L"), (1, ".R"))},
    **{b + L: ((s * 0.095, 0.54, z), (s * 0.098, 0.04, z), "Body") for s, L in ((-1, ".L"), (1, ".R")) for b, z in (("Fore", 0.150), ("Hind", -0.270))},
}


def mother_hangs(tag, q):
    if tag == "Body":
        k = ease((q.y - 0.80) / 0.12) * ease((q.z - 0.22) / 0.06)
        return {"Body": 1 - k, "Head": k}
    return {tag: 1.0}


# ------------------------------------------------------------------------------------------------ the animals (one piece each: they hop)

def bunny():
    p = Cage("Bunny")
    f = fur("#F4E3CF", "#D7B492", 0.0, 0.30, [("#FFFAF0", [((0, 0.11, 0.10), 0.095)])])
    Ball((0, 0.115, -0.02), (0.098, 0.105, 0.115)).egg(p, "Fur", 12, 8, paint=f)
    H = Ball((0, 0.245, 0.045), (0.092, 0.082, 0.084))
    H.egg(p, "Fur", 14, 9, paint=f)
    H.eyes(p, 0.043, 0.008, 0.0150, 0.0205); H.cheeks(p, 0.060, -0.022, 0.0130, 0.0090)
    H.patch(p, oval(0.0095, 0.0070, 10), (0, -0.010), "Folk Blush", 0.002, 0.005)
    H.line(p, [(-0.016, -0.026), (-0.008, -0.032), (0, -0.025), (0.008, -0.032), (0.016, -0.026)], 0.0028, "Folk Line")
    for s in (-1, 1):
        r = Vector((s * 0.036, 0.312, 0.035))
        W = [r, r + Vector((s * 0.010, 0.055, -0.004)), r + Vector((s * 0.022, 0.110, -0.014)), r + Vector((s * 0.034, 0.150, -0.026))]
        blade(p, W, Vector((s * 0.1, 0.1, 1)), [0.017, 0.026, 0.023, 0.004], [0.011, 0.012, 0.010, 0.004], "Fur", 8, paint=lambda q, n, i, j: mix(f(q, n, i, j), "#F3A493", 0.75 * max(0.0, n.z)))
        p.egg((s * 0.058, 0.022, 0.070), (0.028, 0.022, 0.046), "Fur", around=8, along=6, paint=lambda *a: vk.rgb("#FFF6E8"))
        p.egg((s * 0.040, 0.115, 0.092), (0.018, 0.026, 0.020), "Fur", around=8, along=5, paint=lambda *a: vk.rgb("#FFF6E8"))
    p.egg((0, 0.115, -0.138), (0.034, 0.034, 0.034), "Fur", around=8, along=6, paint=lambda *a: vk.rgb("#FFFDF6"))
    return p.finish(subdivide=1)


def hedgehog():
    p = Cage("Hedgehog")
    B = Ball((0, 0.118, -0.020), (0.120, 0.112, 0.130))
    B.egg(p, "Fur", 14, 9, paint=lambda q, n, i, j: mix("#5B3B33", "#8C6148", 0.5 + 0.5 * n.y))
    g = math.pi * (3 - math.sqrt(5))
    for i in range(64):                                     # its spines
        y = 1 - 2 * (i + 0.5) / 64
        d = Vector((math.cos(g * i) * math.sqrt(1 - y * y), y, math.sin(g * i) * math.sqrt(1 - y * y)))
        if d.z > 0.36 or d.y < -0.12:
            continue
        a = B.at + Vector((d.x * 0.112, d.y * 0.104, d.z * 0.122))
        o = (d + Vector((0, 0.10, -0.30))).normalized()
        p.tube([a, a + o * 0.028, a + o * 0.058], [0.0175, 0.0120, 0.0015], "Fur", 5, paint=lambda q, n, i_, j_: mix("#6A4537", "#E9C79A", i_ / 2))
    H = Ball((0, 0.115, 0.078), (0.086, 0.080, 0.062))
    H.egg(p, "Fur", 14, 9, paint=lambda q, n, i, j: mix("#E9BE93", "#FFE9CB", 0.5 + 0.5 * n.y))
    N = Ball((0, 0.098, 0.138), (0.030, 0.026, 0.034))
    N.egg(p, "Fur", 10, 6, paint=lambda *a: vk.rgb("#FFE9CB"))
    p.egg((0, 0.106, 0.172), (0.0125, 0.0110, 0.0100), "Folk Eye", around=8, along=6)
    H.eyes(p, 0.042, 0.018, 0.0140, 0.0190); H.cheeks(p, 0.058, -0.014, 0.0120, 0.0085)
    for s in (-1, 1):
        p.egg((s * 0.066, 0.186, 0.052), (0.022, 0.022, 0.011), "Fur", around=8, along=5, paint=lambda *a: vk.rgb("#D79C74"))
        for z in (0.062, -0.075):
            p.egg((s * 0.058, 0.014, z), (0.024, 0.016, 0.030), "Fur", around=8, along=5, paint=lambda *a: vk.rgb("#C98D66"))
    return p.finish(subdivide=1)


def frog():
    p = Cage("Frog")
    f = fur("#8ED84F", "#4FA544", 0.0, 0.18, [("#FFF6CC", [((0, 0.052, 0.105), 0.085)])])
    B = Ball((0, 0.095, 0.0), (0.122, 0.090, 0.112))
    B.egg(p, "Fur", 14, 9, paint=f)
    for s in (-1, 1):
        E = Ball((s * 0.062, 0.176, 0.036), (0.040, 0.040, 0.038))
        E.egg(p, "Fur", 12, 8, paint=f)
        E.patch(p, oval(0.0230, 0.0255, 14), (0, 0.004), "Folk Eye", 0.002, 0.004)
        E.patch(p, oval(0.0080, 0.0085, 8), (-0.006, 0.014), "Folk Glint", 0.0055, 0.002)
        p.egg((s * 0.112, 0.045, -0.030), (0.040, 0.046, 0.062), "Fur", around=8, along=6, paint=f)
        p.egg((s * 0.118, 0.010, 0.040), (0.036, 0.012, 0.036), "Fur", around=8, along=5, paint=f)
        p.egg((s * 0.066, 0.016, 0.098), (0.022, 0.018, 0.024), "Fur", around=8, along=5, paint=f)
    B.line(p, [(-0.066, 0.012), (-0.040, -0.008), (0.0, -0.016), (0.040, -0.008), (0.066, 0.012)], 0.0046, "Folk Line")
    B.cheeks(p, 0.080, 0.002, 0.0135, 0.0095)
    return p.finish(subdivide=1)


def flap(s, at, away=1.0):
    return None


def ladybird():
    p = Cage("Ladybird")
    p.egg((0, 0.098, -0.020), (0.112, 0.100, 0.118), "Fur", around=16, along=10, paint=lambda q, n, i, j: mix(mix("#D8301F", "#FF6A4A", 0.5 + 0.5 * n.y), "#2E2238", 1.0 if abs(q.x) < 0.006 and q.y > 0.08 else 0.0))
    B = Ball((0, 0.098, -0.020), (0.112, 0.100, 0.118))
    for x, y, z, r in ((0.055, 0.70, 0.45, 0.024), (0.080, 0.35, -0.25, 0.026), (0.042, 0.85, -0.45, 0.021), (0.088, 0.25, 0.42, 0.017)):
        for s in (-1, 1):
            d = Vector((s * x / 0.112, y, z)).normalized()
            c = B.at + Vector((d.x * B.r.x, d.y * B.r.y, d.z * B.r.z))
            n = Vector((d.x / B.r.x, d.y / B.r.y, d.z / B.r.z)).normalized()
            u = n.cross(UP).normalized(); w = n.cross(u)
            p.rows([[tuple(c + (u * math.cos(TAU * j / 10) + w * math.sin(TAU * j / 10)) * r * k + n * h) for j in range(10 if k else 1)] for k, h in ((1.0, -0.006), (0.92, 0.0022), (0.0, 0.0050))], "Bug Black", cap0=False, cap1=False, out=tuple(B.at))
    H = Ball((0, 0.092, 0.086), (0.070, 0.066, 0.056))
    H.egg(p, "Fur", 12, 8, paint=lambda q, n, i, j: mix("#2A1F36", "#4A3A5C", 0.5 + 0.5 * n.y))
    for s in (-1, 1):
        H.patch(p, oval(0.0200, 0.0240, 12), (s * 0.030, 0.012), "Folk Glint", 0.0015, 0.003)
        H.patch(p, oval(0.0115, 0.0145, 10), (s * 0.026, 0.010), "Folk Eye", 0.0048, 0.002)
        p.tube([(s * 0.022, 0.146, 0.095), (s * 0.034, 0.176, 0.108), (s * 0.052, 0.190, 0.112)], [0.0050, 0.0042, 0.0042], "Bug Black", 5)
        p.egg((s * 0.056, 0.194, 0.112), (0.0095, 0.0095, 0.0095), "Bug Black", around=7, along=5)
    H.line(p, [(-0.018, -0.018), (0, -0.027), (0.018, -0.018)], 0.0032, "Folk Tongue")
    H.cheeks(p, 0.050, -0.012, 0.010, 0.007)
    for s in (-1, 1):
        for z in (0.05, -0.02, -0.08):
            p.egg((s * 0.078, 0.012, z), (0.018, 0.013, 0.014), "Bug Black", around=7, along=5)
    return p.finish(subdivide=1)


def bee():
    p = Cage("Bee")

    def stripes(q, n, i, j):
        k = (q.z + 0.02) * 26
        return mix(mix("#F5A81C", "#FFD84A", 0.5 + 0.5 * n.y), "#3A2636", 1.0 if math.sin(k * 1.9 + 0.6) < -0.25 and q.z < 0.05 else 0.0)
    p.egg((0, 0.120, -0.030), (0.088, 0.086, 0.120), "Fur", around=14, along=16, turn=Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0))), paint=stripes) if False else None
    rows = []
    for i in range(15):
        a = math.pi * i / 14
        z, r = -0.030 - math.cos(a) * -0.122, math.sin(a)
        rows.append([(math.cos(TAU * j / 14) * 0.088 * r, 0.120 + math.sin(TAU * j / 14) * 0.086 * r, z) for j in range(14 if 0 < i < 14 else 1)])
    p.rows(rows, "Fur", paint=stripes)
    H = Ball((0, 0.128, 0.080), (0.074, 0.070, 0.060))
    H.egg(p, "Fur", 12, 8, paint=lambda q, n, i, j: mix("#F5A81C", "#FFDD5C", 0.5 + 0.5 * n.y))
    H.eyes(p, 0.034, 0.008, 0.0145, 0.0195); H.cheeks(p, 0.050, -0.018, 0.0110, 0.0080)
    H.line(p, [(-0.016, -0.020), (0, -0.029), (0.016, -0.020)], 0.0032, "Folk Line")
    for s in (-1, 1):
        p.tube([(s * 0.022, 0.186, 0.088), (s * 0.030, 0.216, 0.102), (s * 0.044, 0.232, 0.110)], [0.0046, 0.0038, 0.0038], "Bug Black", 5)
        p.egg((s * 0.047, 0.236, 0.111), (0.0095, 0.0095, 0.0095), "Bug Black", around=7, along=5)
        r = Vector((s * 0.030, 0.196, -0.020))
        d = Vector((s * 0.80, 0.55, -0.20)).normalized()
        blade(p, [r, r + d * 0.05, r + d * 0.105, r + d * 0.145], Vector((-s * 0.3, 0.5, 0.8)), [0.016, 0.042, 0.047, 0.020], 0.005, "Bug Wing", 8, "Flap", sway=1.0)
    p.tube([(0, 0.120, -0.146), (0, 0.120, -0.176)], [0.012, 0.002], "Bug Black", 6)
    return p.finish(subdivide=1)


def robin():
    p = Cage("Robin")
    f = fur("#9A7B62", "#7A5C4C", 0.05, 0.24, [("#FF7A3D", [((0, 0.140, 0.120), 0.098)]), ("#FFF4E0", [((0, 0.045, 0.045), 0.070)])])
    B = Ball((0, 0.130, 0.0), (0.102, 0.106, 0.104))
    B.egg(p, "Fur", 14, 10, paint=f)
    B.eyes(p, 0.040, 0.046, 0.0125, 0.0165); B.cheeks(p, 0.060, 0.022, 0.0105, 0.0075)
    p.tube([(0, 0.156, 0.096), (0, 0.153, 0.118), (0, 0.148, 0.138)], [0.0150, 0.0110, 0.0020], "Beak", 6)
    for s in (-1, 1):
        r = Vector((s * 0.088, 0.150, -0.005))
        d = Vector((s * 0.88, 0.10, -0.45)).normalized()
        blade(p, [r, r + d * 0.045, r + d * 0.095, r + d * 0.135], Vector((0.0, 1.0, 0.25)), [0.022, 0.040, 0.034, 0.008], [0.012, 0.012, 0.009, 0.004], "Fur", 8, "Flap", paint=lambda q, n, i, j: mix("#8A6A55", "#5E463C", i / 3), sway=1.0)
        p.tube([(s * 0.034, 0.055, 0.010), (s * 0.036, 0.014, 0.012), (s * 0.038, 0.005, 0.026), (s * 0.038, 0.005, 0.052)], [0.0085, 0.0080, 0.0080, 0.0060], "Beak", 5)
    blade(p, [(0, 0.120, -0.085), (0, 0.135, -0.135), (0, 0.150, -0.180)], Vector((0, 1, 0.2)), [0.026, 0.030, 0.022], [0.012, 0.009, 0.005], "Fur", 8, paint=lambda *a: vk.rgb("#6E5244"))
    return p.finish(subdivide=1)


def bear():
    p = Cage("Bear")
    f = fur("#A87350", "#7D5039", 0.1, 1.2, [("#E9C196", [((0, 0.45, 0.32), 0.27)])])
    Ball((0, 0.44, 0.0), (0.34, 0.40, 0.31)).egg(p, "Fur", 16, 10, paint=f)
    H = Ball((0, 0.98, 0.06), (0.30, 0.26, 0.26))
    H.egg(p, "Fur", 16, 10, paint=f)
    M = Ball((0, 0.90, 0.29), (0.125, 0.095, 0.090))
    M.egg(p, "Fur", 12, 8, paint=lambda q, n, i, j: mix("#E2B98D", "#FFE6C4", 0.5 + 0.5 * n.y))
    M.patch(p, oval(0.048, 0.030, 12), (0, 0.040), "Folk Eye", 0.004, 0.012)
    M.line(p, [(-0.055, -0.018), (-0.028, -0.040), (0, -0.020), (0.028, -0.040), (0.055, -0.018)], 0.009, "Folk Line")
    H.eyes(p, 0.125, 0.030, 0.036, 0.050); H.cheeks(p, 0.185, -0.055, 0.036, 0.024)
    for s in (-1, 1):
        E = Ball((s * 0.215, 1.185, 0.02), (0.090, 0.088, 0.048))
        E.egg(p, "Fur", 12, 7, paint=f)
        E.patch(p, oval(0.050, 0.048, 12), (0, -0.006), "Folk Blush", 0.003, 0.004)
        limb(p, [(s * 0.22, 0.68, 0.04), (s * 0.36, 0.56, 0.11), (s * 0.385, 0.40, 0.20)], [0.105, 0.108, 0.104], "Fur", 12, paint=f)
        p.egg((s * 0.18, 0.09, 0.20), (0.125, 0.095, 0.155), "Fur", around=10, along=7, paint=f)
        F = Ball((s * 0.18, 0.09, 0.20), (0.125, 0.095, 0.155))
        F.patch(p, oval(0.062, 0.048, 12), (0, 0.0), "Folk Blush", 0.004, 0.006)
    return p.finish(subdivide=1)


def owl():
    p = Cage("Owl")
    f = fur("#C9A27C", "#8E6A50", 0.1, 1.0, [("#FFF0D6", [((0, 0.38, 0.32), 0.25)])])
    B = Ball((0, 0.50, 0.0), (0.34, 0.47, 0.30))
    B.egg(p, "Fur", 16, 11, paint=f)
    for s in (-1, 1):
        B.patch(p, oval(0.128, 0.132, 18), (s * 0.120, 0.170), "Fur", 0.004, 0.012, paint=lambda *a: vk.rgb("#FFF6E4"))
        B.patch(p, oval(0.080, 0.084, 16), (s * 0.110, 0.170), "Beak", 0.016, 0.004)
        B.patch(p, oval(0.054, 0.060, 14), (s * 0.108, 0.168), "Folk Eye", 0.021, 0.004)
        B.patch(p, oval(0.020, 0.020, 10), (s * 0.108 - 0.018, 0.192), "Folk Glint", 0.027, 0.003)
        r = Vector((s * 0.17, 0.90, 0.02))
        blade(p, [r, r + Vector((s * 0.05, 0.09, 0)), r + Vector((s * 0.12, 0.17, -0.01))], Vector((0, 0, 1)), [0.075, 0.050, 0.006], [0.045, 0.03, 0.006], "Fur", 8, paint=f)
        r = Vector((s * 0.30, 0.66, -0.02))
        d = Vector((s * 0.92, -0.25, -0.20)).normalized()
        blade(p, [r, r + d * 0.16, r + d * 0.34, r + d * 0.50], Vector((0, 0.8, 0.5)), [0.09, 0.15, 0.13, 0.03], [0.04, 0.04, 0.03, 0.01], "Fur", 8, "Flap", paint=lambda q, n, i, j: mix("#A67F5F", "#6E5040", i / 3), sway=1.0)
        for o in (-0.05, 0.0, 0.05):
            p.egg((s * 0.13 + o, 0.050, 0.10), (0.028, 0.032, 0.075), "Beak", around=7, along=5)
    p.tube([tuple(B.on(0, 0.110, 0.0)[0]), tuple(B.on(0, 0.095, 0.045)[0]), tuple(B.on(0, 0.055, 0.060)[0])], [0.040, 0.032, 0.006], "Beak", 8)
    return p.finish(subdivide=1)




MAKERS = {
    "Kid0": lambda: kid("Kid0", 0), "Kid1": lambda: kid("Kid1", 1), "Kid2": lambda: kid("Kid2", 2), "Mother": mother,
    "Bunny": bunny, "Hedgehog": hedgehog, "Frog": frog, "Ladybird": ladybird, "Bee": bee, "Robin": robin, "Bear": bear, "Owl": owl,
}
for n_, (make_, _, _) in foes.MAKERS.items():
    MAKERS[n_] = make_
for n_ in foes.RUNES:
    MAKERS["Rune_" + n_] = lambda n_=n_: foes.rune(n_)


def build(names=None):
    return [MAKERS[n]() for n in names or MAKERS]


def skeleton(o, name, B, hangs_):
    """That one's bones, for those who walk with their legs."""
    a = bpy.data.armatures.new(name + " bones")
    ob = bpy.data.objects.new(name + " bones", a)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (h, t, up) in B.items():
        e = a.edit_bones.new(n)
        e.head, e.tail = U(h), U(t)
        if up:
            e.parent = a.edit_bones[up]
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.location = o.location
    tags, part = o["tags"], o.data.attributes["part"].data
    for v in o.data.vertices:
        for bone, w in hangs_(tags[part[v.index].value - 1], back(v.co)).items():
            if w > 0.001:
                assert bone in B, bone
                (o.vertex_groups.get(bone) or o.vertex_groups.new(name=bone)).add([v.index], w, "REPLACE")
    m = o.modifiers.new("Skeleton", "ARMATURE")
    m.object = ob
    o.parent = ob
    o.location = (0, 0, 0)
    bpy.context.view_layer.objects.active = o
    while o.modifiers.find("Skeleton") > 0:
        bpy.ops.object.modifier_move_up(modifier="Skeleton")
    return ob


if __name__ == "__main__":
    import argparse
    import look
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--who", default=",".join(MAKERS))
    ap.add_argument("--turn", type=float, default=25)
    ap.add_argument("--cols", type=int, default=6)
    ap.add_argument("--samples", type=int, default=32)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    look.clear()
    names = a.who.split(",")
    obs = build(names)
    tris = {}
    for i, o in enumerate(obs):
        q = o.data
        tris[o.name] = sum(len(f.vertices) - 2 for f in q.polygons)
        for m in o.modifiers:
            m.levels = m.render_levels = 2
        size = max(max(o.dimensions), 0.2)
        o.scale = (1 / size,) * 3
        o.rotation_euler = (0, 0, math.radians(a.turn))
        o.location = ((i % a.cols) * 1.25, 0, -(i // a.cols) * 1.3)
    print("TRIS", tris)
    for m in bpy.data.materials:
        n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
        n.inputs["Roughness"].default_value = {"Folk Eye": 0.2, "Horn Gold": 0.28, "Rune Gold": 0.3}.get(m.name, 0.6)
        if "Glint" in m.name:
            n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = (*[vk.lin(v) for v in vk.rgb(vk.COLOURS[m.name])], 1), 0.9
    look.studio(a.samples, "#BFD9C8")
    s = bpy.context.scene
    for o in [o for o in s.objects if o.type == "LIGHT"]:
        o.location = Vector(o.location) * 3 + Vector(((a.cols - 1) * 0.6, 0, 0)); o.data.energy *= 9 * 1.6; o.data.size *= 3
    rows = -(-len(obs) // a.cols)
    w, h = a.cols * 1.25, rows * 1.3
    c = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    s.collection.objects.link(c); s.camera = c
    c.data.type, c.data.ortho_scale = "ORTHO", max(w, h)
    mid = Vector(((a.cols - 1) * 0.625, 0, 0.45 - (rows - 1) * 0.65))
    c.location = mid + Vector((0, -10, 1.0))
    c.rotation_euler = (mid - Vector(c.location)).to_track_quat("-Z", "Y").to_euler()
    s.render.resolution_x, s.render.resolution_y = int(300 * a.cols), int(300 * a.cols * h / w)
    look.shoot(a.out)
    print("SHOTS 1")
