"""Dino (2026-12-23): the old valley's own hero, built anew on clean cages: the same bright green with a cream muzzle and belly, big round eyes on
top of his head with heavy lids, golden plates down his back and the red scarf streaming behind him. He is seen from behind nearly all the time, so
his back is what's designed: a pear of a body, a thick tail that swings with every step, the plates (they show how he leans), the scarf (it shows how
fast he is).

What was wrong with the old one, and how it is now: the scarf stood off his neck like a pipe (it is laid on the skin, found by looking for it), the
smile was dashed (one tube on the skin), the claws floated (set into the toes), smudges in the folds (the light is worked out on the finished
surface). The skeleton keeps the old one's names and places, so his clips, Vishu! and Gara! know him."""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

import vk
from vk import Cage, U, back

SKIN, BELLY, PLATE = "Dino Skin", "Dino Belly", "Dino Plate"


def green(p, n, i=0, j=0):
    """His skin: light below and in front, deep green over the back."""
    c = vk.mix("#93EA80", "#58D672", vk.ease((n.y + 0.55) / 0.8))
    return vk.mix(c, "#34AA66", 0.85 * vk.ease((n.y * 0.75 - n.z * 0.45 + 0.02) / 0.8))


skin_paint = vk.over(SKIN, green)

N = 12      # columns round the body: a face right in the middle of the back and one of the belly

# the body from the tail's tip to the neck: z, y (its middle), how far the way has turned upward (degrees), half its width, toward the back, toward the belly
BODY = [
    (-1.40, 0.640, -16, 0.034, 0.034, 0.034), (-1.29, 0.600, -14, 0.074, 0.074, 0.070), (-1.08, 0.545, -9, 0.128, 0.122, 0.118), (-0.86, 0.515, 0, 0.186, 0.174, 0.170),
    (-0.65, 0.520, 9, 0.252, 0.232, 0.225), (-0.45, 0.560, 19, 0.326, 0.294, 0.288), (-0.26, 0.625, 31, 0.392, 0.350, 0.345), (-0.085, 0.720, 47, 0.425, 0.372, 0.380),
    (0.030, 0.845, 64, 0.408, 0.340, 0.362), (0.080, 0.970, 77, 0.352, 0.285, 0.310), (0.100, 1.075, 84, 0.290, 0.235, 0.255), (0.110, 1.170, 88, 0.240, 0.200, 0.212),
]
# the head from its back to the nose: z, y, half its width, up, down. A big round skull, a long, broad, friendly muzzle
HEAD = [
    (-0.300, 1.400, 0.150, 0.150, 0.110), (-0.235, 1.400, 0.290, 0.280, 0.200), (-0.080, 1.405, 0.410, 0.378, 0.285), (0.100, 1.405, 0.455, 0.400, 0.318), (0.270, 1.385, 0.448, 0.340, 0.318),
    (0.400, 1.350, 0.425, 0.262, 0.290), (0.510, 1.332, 0.408, 0.215, 0.266), (0.615, 1.324, 0.376, 0.186, 0.238), (0.700, 1.322, 0.300, 0.146, 0.184), (0.745, 1.324, 0.165, 0.082, 0.098),
]
# round the head: where its twelve columns run. At the front the cream (from the 8th to the 11th) comes up to the smile
ROUND = [15 + 30 * j for j in range(12)]
MUZZLE = [28, 52, 78, 102, 128, 152, 173, 194, 240, 300, 346, 367]
EYE = (0.228, 1.640, 0.262)     # (his right one: x mirrored)
EYE_R = 0.132
TAILS = ((-1, 0.60), (1, 0.74))      # the scarf's two ends: which side, how long


def body_ring(r):
    z, y, t, w, a, b = r
    c, s = math.cos(math.radians(t)), math.sin(math.radians(t))
    out = []
    for j in range(N):
        u = 2 * math.pi * (j + 0.5) / N      # from the right, over the back
        x, h = math.cos(u) * w, math.sin(u)
        h *= a if h > 0 else b
        out.append((x, y + h * c, z - h * s))
    return out


def body():
    p = Cage("Dino")
    # the belly: three columns wide, from under the tail to the neck
    p.rows([body_ring(r) for r in BODY], lambda i, j: BELLY if j in (7, 8, 9) and i >= 3 else SKIN, tag="body", paint=lambda q, n, i, j: (1, 1, 1) if 7 <= j <= 10 else skin_paint(q, n, i, j))
    # the head
    rows = []
    for i, (z, y, w, a, b) in enumerate(HEAD):
        row = []
        for j in range(N):
            u = math.radians(ROUND[j] + (MUZZLE[j] - ROUND[j]) * vk.ease((i - 2) / 4.0))
            h = math.sin(u)
            row.append((math.cos(u) * w, y + h * (a if h > 0 else b), z))
        rows.append(row)
    # the cream: his jaw and the front of the muzzle under the smile
    p.rows(rows, lambda i, j: BELLY if j in (7, 8, 9) and i >= 2 else SKIN, tag="Head", cap1=[([7, 8, 9, 10], BELLY), ([10, 11, 0, 1, 2, 3, 4, 5, 6, 7], SKIN)], paint=lambda q, n, i, j: (1, 1, 1) if 7 <= j <= 10 else skin_paint(q, n, i, j))
    for s in (-1, 1):
        L = "L" if s < 0 else "R"      # (his left is the screen's left from behind: x < 0)
        # the lid: a dome over the back and the top of the eye, that's the bump one sees from behind
        c = Vector((s * EYE[0], EYE[1], EYE[2]))
        p.egg(tuple(c + Vector((s * 0.004, 0.026, -0.078))), (EYE_R * 1.24, EYE_R * 1.22, EYE_R * 1.22), SKIN, around=10, along=8, tag="Head", paint=vk.over(SKIN, lambda q, n, i, j: vk.mix("#58D672", "#34AA66", 0.5 + 0.5 * n.y)))
        # the leg: a full thigh, a knee a little ahead, the shin back to the ankle
        leg = [(0.250, 0.800, -0.12, 0.110, 0.140), (0.282, 0.700, -0.12, 0.178, 0.225), (0.296, 0.560, -0.075, 0.188, 0.225), (0.296, 0.420, -0.020, 0.160, 0.180), (0.290, 0.300, -0.045, 0.132, 0.142),
               (0.286, 0.195, -0.080, 0.120, 0.126), (0.286, 0.100, -0.080, 0.116, 0.122)]
        rows = [[(s * x + math.cos(2 * math.pi * (j + 0.5) / 10) * w, y, z + math.sin(2 * math.pi * (j + 0.5) / 10) * d) for j in range(10)] for x, y, z, w, d in leg]
        p.rows(rows, SKIN, tag="leg." + L, paint=skin_paint)
        # the foot: broad, flat below, round in front
        foot = [(-0.225, 0.060, 0.070, 0.055), (-0.185, 0.078, 0.115, 0.074), (-0.060, 0.092, 0.146, 0.090), (0.090, 0.086, 0.160, 0.084), (0.195, 0.072, 0.156, 0.070), (0.255, 0.060, 0.112, 0.054)]
        rows = []
        for z, y, w, h in foot:
            row = []
            for j in range(10):
                u = 2 * math.pi * (j + 0.5) / 10
                yy = y + math.sin(u) * h
                row.append((s * 0.290 + math.cos(u) * w, max(0.004, yy), z))
            rows.append(row)
        p.rows(rows, SKIN, tag="Foot." + L, paint=skin_paint)
        # the arm: short, held in front
        p.tube([(s * 0.250, 1.010, 0.165), (s * 0.325, 0.960, 0.235), (s * 0.372, 0.910, 0.320), (s * 0.380, 0.875, 0.405), (s * 0.376, 0.858, 0.470), (s * 0.374, 0.852, 0.500)],
               [0.080, 0.088, 0.080, 0.074, 0.072, 0.044], SKIN, around=8, tag="arm." + L, paint=skin_paint)
    ob = p.finish(subdivide=1)
    return ob


def plate(p, at, up, along, size, tag):
    """A rounded triangle standing on the back: thick at its foot."""
    up, along = Vector(up).normalized(), Vector(along).normalized()
    along = (along - up * along.dot(up)).normalized()
    side = up.cross(along)
    at = Vector(at)
    rows = []
    for h, l, t in ((-0.070, 0.100, 0.056), (0.020, 0.112, 0.066), (0.095, 0.088, 0.056), (0.160, 0.050, 0.036), (0.186, 0.018, 0.016)):
        c = at + up * h * size - along * 0.16 * max(0.0, h) * size
        rows.append([tuple(c + along * l * size * a + side * t * size * b) for a, b in ((1, 0), (0.55, 1), (-0.55, 1), (-1, 0), (-0.55, -1), (0.55, -1))])
    p.rows(rows, PLATE, tag=tag, paint=lambda q, n, i, j: vk.ramp([(0.0, "#FF8A35"), (0.35, "#FFA93A"), (1.0, "#FFE066")], (i - 0.6) / 3.2))


def details(ob):
    """What sits on the skin: placed by looking for the finished surface."""
    t = vk.tree_of([vk.made(ob)])

    def skin(frm, to):
        a = U(frm)
        d = (U(to) - a).normalized()
        hit, n, _, _ = t.ray_cast(a, d, 5.0)
        return back(hit), back(n)
    p = Cage("Dino Details")
    # the plates down his middle, biggest over the hips; between the neck's and the hips' sits the scarf's knot
    for frm, to, size, tag in (((0, 2.4, 0.10), (0, 1.4, 0.10), 0.86, "Head"), ((0, 2.1, -0.80), (0, 1.42, 0.0), 0.98, "Head"),
                               ((0, 1.50, -1.0), (0, 0.76, 0.0), 1.22, "Hips"), ((0, 1.5, -0.76), (0, 0.62, -0.22), 1.18, "Hips"), ((0, 1.5, -0.66), (0, 0.55, -0.46), 1.00, "Tail1"),
                               ((0, 1.4, -0.74), (0, 0.5, -0.71), 0.82, "Tail2"), ((0, 1.4, -0.95), (0, 0.5, -0.94), 0.64, "Tail3"), ((0, 1.4, -1.15), (0, 0.5, -1.15), 0.46, "Tail4")):
        at, n = skin(frm, to)
        plate(p, at, n, (0, 0.3, 1) if tag in ("Hips", "Spine") else (0, 0, 1), size, tag)
    # what needs no rounding: eyes, claws, nostrils
    q_ = p
    p = Cage("Dino Face")
    face = {}
    for s in (-1, 1):
        L = "L" if s < 0 else "R"
        for i in (-1, 0, 1):
            p.egg((s * 0.290 + i * 0.096, 0.046, 0.238 - abs(i) * 0.020), (0.040, 0.041, 0.054), "Dino Claw", around=8, along=5, tag="Foot." + L)
        for i in (-1, 1):
            p.egg((s * 0.374 + i * 0.034, 0.846, 0.505), (0.024, 0.024, 0.034), "Dino Claw", around=7, along=5, tag="Hand." + L)
        c = Vector((s * EYE[0], EYE[1], EYE[2]))
        z = Vector((s * 0.20, 0.10, 1.0)).normalized()
        x = Vector((0, 1, 0)).cross(z).normalized()
        m = Matrix((x, z.cross(x), z)).transposed()
        on = lambda u, v, w: tuple(c + m @ Vector((u, v, w)))
        p.egg(tuple(c), (EYE_R, EYE_R * 1.04, EYE_R * 0.98), "Dino Eye White", turn=m, around=20, along=12, tag="Eye." + L)
        # pupil and glints lie on the ball, bent as it is: their edges stay clean from everywhere

        def on_ball(u0, v0, wide, tall, lift, stuff, n):
            rows = []
            for k, h in ((1.03, 0.985), (0.98, 1.0 + lift), (0.55, 1.004 + lift)):
                row = []
                for j in range(n):
                    a = 2 * math.pi * j / n
                    u, v = u0 + math.cos(a) * wide * k, v0 + math.sin(a) * tall * k
                    row.append(on(EYE_R * h * u, EYE_R * h * v * 1.04, EYE_R * h * 0.98 * math.sqrt(max(0.0, 1 - u * u - v * v))))
                rows.append(row)
            rows.append([on(EYE_R * (1.006 + lift) * u0, EYE_R * (1.006 + lift) * v0 * 1.04, EYE_R * (1.006 + lift) * 0.98 * math.sqrt(1 - u0 * u0 - v0 * v0))])
            p.rows(rows, stuff, cap0=False, tag="Eye." + L, out=lambda mm: U(tuple(z)))
        on_ball(-s * 0.10, 0.02, 0.60, 0.69, 0.020, "Dino Eye", 22)
        on_ball(-s * 0.10 - 0.20, 0.32, 0.200, 0.215, 0.030, "Dino Glint", 12)
        on_ball(-s * 0.10 + 0.20, -0.27, 0.095, 0.100, 0.030, "Dino Glint", 9)
        # shut and glad: the lid all the way down, and an arch
        p.egg(tuple(c), (EYE_R * 1.01, EYE_R * 1.05, EYE_R * 1.02), SKIN, turn=m, around=18, along=11, tag="EyeHappy." + L, paint=vk.over(SKIN, lambda q, n, i, j: vk.rgb("#58D672")))
        arc = []
        for i in range(9):
            a = math.pi * (0.06 + 0.88 * i / 8)
            u, v = math.cos(a) * 0.082, math.sin(a) * 0.072 - 0.026
            arc.append(on(u, v, EYE_R * 1.02 * math.sqrt(max(0.0, 1 - (u / EYE_R) ** 2 - (v / EYE_R) ** 2)) + 0.002))
        p.tube(arc, [0.009] + [0.017] * 7 + [0.009], "Dino Eye", around=6, tag="EyeHappy." + L)
        face[L] = tuple(c)
        at, n = skin((s * 0.120, 1.78, 1.6), (s * 0.110, 1.37, 0.72))
        p.egg(tuple(Vector(at) - Vector(n) * 0.004), (0.024, 0.017, 0.022), "Dino Line", around=8, along=4, tag="Head")
        at, n = skin((s * 1.4, 1.46, 0.42), (s * 0.10, 1.40, 0.36))
        q = Vector(n).to_track_quat("Z", "Y").to_matrix()
        p.egg(tuple(Vector(at) - Vector(n) * 0.007), (0.058, 0.040, 0.013), "Dino Blush", turn=q, around=20, along=4, tag="Head")
    f = p
    p = q_
    # the mouth: a wide smile along the muzzle; open: a dark mouth with a tongue
    smile = []
    for i in range(13):
        a = math.radians(-76 + 152 * i / 12)
        y = 1.246 + 0.066 * (abs(a) / 1.32) ** 2.4
        q, n = skin((math.sin(a) * 2, y, 0.32 + math.cos(a) * 2), (0, y, 0.32))
        smile.append(tuple(Vector(q) + Vector(n) * 0.002))
    p.tube(smile, [0.008] + [0.0145] * 11 + [0.008], "Dino Line", around=6, tag="Mouth")
    q, n = skin((0, 1.17, 2), (0, 1.226, 0.4))
    m = Matrix.Rotation(math.radians(14), 3, "X")
    p.egg((q[0], q[1] - 0.012, q[2] - 0.040), (0.172, 0.092, 0.072), "Dino Mouth", turn=m, around=14, along=8, tag="MouthOpen")
    p.egg((q[0], q[1] - 0.054, q[2] - 0.014), (0.108, 0.040, 0.056), "Dino Tongue", turn=m, around=10, along=6, tag="MouthOpen")
    face["Mouth"] = q
    # the scarf: a soft roll laid on the skin of his neck, low in front, high behind; a knot, and two tails for the wind
    red = lambda q, n, i, j: vk.mix((1, 1, 1), "#C2606E", 0.75 * vk.ease((-n.y + 0.15) / 0.9))
    n_ = 24
    rows = []
    for k in range(n_ + 1):
        a = 2 * math.pi * k / n_
        c, q = math.cos(a), math.sin(a)      # (from behind, round over his right)
        y = 1.056 + 0.042 * c
        # the neck there: as wide as the body's rings say, a little less for its roundness
        at = Vector((q * 0.300, y, 0.098 - c * (0.243 if c > 0 else 0.262)))
        d = Vector((q / 0.300, 0, -c / (0.243 if c > 0 else 0.262))).normalized()
        at = at + d * 0.012
        r, h = 0.060 + 0.007 * math.sin(a * 5), 0.080 + 0.010 * math.sin(a * 3 + 1)
        rows.append([tuple(at + d * math.cos(2 * math.pi * j / 8) * r + Vector((0, 1, 0)) * math.sin(2 * math.pi * j / 8) * h) for j in range(8)])
    p.rows(rows, "Dino Scarf", cap0=False, cap1=False, tag="scarf", paint=red)
    knot = Vector((0, 1.095, 0.098 - 0.243 - 0.085))
    p.egg(tuple(knot), (0.082, 0.076, 0.062), "Dino Scarf", around=10, along=6, tag="scarf", paint=red)
    face["Knot"] = tuple(knot)
    for s, long_ in TAILS:
        L = "L" if s < 0 else "R"
        rows = []
        for i in range(8):
            t = i / 7
            c = knot + Vector((s * (0.035 + 0.075 * t), 0.012 - 0.040 * t, -long_ * t - 0.01))
            w, th = 0.042 + 0.068 * vk.ease(t * 1.5), 0.024 - 0.008 * t
            tilt = Vector((math.cos(0.42 * s), math.sin(0.42 * s) * -1, 0))
            up = Vector((0, 0, -1)).cross(tilt).normalized()
            up = up if up.y > 0 else -up
            rows.append([tuple(c + tilt * w * u + up * th * v) for u, v in ((1, 0), (0.6, 1), (-0.6, 1), (-1, 0), (-0.6, -1), (0.6, -1))])
        e_ = p.rows(rows, "Dino Scarf", tag="tails." + L, paint=lambda q, n, i, j: vk.mix(red(q, n, i, j), "#FFFFFF", 0.0) if i != 6 else vk.mix((1, 1, 1), "#C2606E", 0.2))
        p.sharpen(e_[-1:], 0.7)
    d = p.finish(subdivide=1)
    return d, f.finish(subdivide=0), face
