"""The skirts. The full ones are cut flat, as a tailor would, and let fall over the body by Blender's cloth simulation: their folds are real."""
import math

from mathutils import Vector, noise

import doll
from kit import (Piece, arm_point, clamp, curve, displace, down_the_side, drape, ease, lerp, material, relax, round_at, torso, wrinkle)
from tops import TAU, band, cotton, front, neck_ring, on_chest, petal, satin, star

WAIST = -0.80


def stand(z0=-0.6, z1=-1.6, hips=0.0, bell=None):
    """What the cloth falls on: hips and legs in one, a little fuller than the body. bell: a petticoat, [(depth, how far out)]."""
    b = Piece("stand", "torso", "doll")

    def f(u, v):
        z = lerp(z0, z1, v)
        a = TAU * u
        if bell:
            w, d, y = torso(max(z, -1.0))
            r = curve(bell, -z)
            return Vector((-math.sin(a) * (w + r), math.cos(a) * (d + r) + y, z))
        if z > -1.10:
            return round_at(z, a, 0.004 + hips)
        w, d, y = torso(-1.10)
        t = ease(-1.10, -1.6, z)
        return Vector((-math.sin(a) * (w + hips) * lerp(1, 0.94, t), math.cos(a) * (d + hips) * lerp(1, 0.85, t), z))
    b.grid(f, 40, 24, material("Stand", "#888888"), cap0="flat", cap1="flat")
    return b.finish()


def fall(ob, frames, hips=0.0, z1=-1.6, pin_to=None, bell=None, **kw):
    import bpy
    s = stand(hips=hips, z1=z1, bell=bell)
    top = pin_to if pin_to is not None else WAIST - 0.045
    drape(ob, [s], frames=frames, pin=lambda p: 1.0 if p.z > top else 0.0, **kw)
    bpy.data.objects.remove(s)


def cone(b, mat, length, start_room, flare, nu, nv, top=WAIST, gathers=0, depth=0.0, cap1="in", round_=0.85, curl=1.0, seed=0.0):
    """Cloth standing out from the waist: flare = how far out per length (the simulation lets it fall from here)."""
    def fn(u, v):
        a = TAU * u
        s = length * v
        base = round_at(top, a, start_room)
        c = Vector((0, base.y * 0, top))
        d = Vector((-math.sin(a), math.cos(a) * round_, 0))
        g = depth * math.sin(gathers * a + 1.3 * math.sin(a * 3 + seed)) * ease(0, 0.12, v) if gathers else 0
        out = flare * s ** curl
        down = math.sqrt(max(0.0, s * s - min(out, s * 0.999) ** 2))
        return base + d * (out + g) + Vector((0, 0, -down))
    return b.grid(fn, nu, nv, mat, cap1=cap1)


def bottom_ballgown():
    """A floor-length satin skirt gathered into the waist, over a stiff petticoat."""
    s = satin()
    b = Piece("bottom_ballgown.skirt", "skirt", "bottom")
    cone(b, s, 2.36, 0.020, 0.66, 230, 50, gathers=20, depth=0.030, cap1=None, curl=0.90)
    ob = b.finish()
    fall(ob, 34, z1=-2.9, bell=[(0.6, 0.0), (0.80, 0.008), (0.95, 0.12), (1.25, 0.27), (1.8, 0.42), (2.5, 0.56), (3.0, 0.63)], stiff=0.7, bend=2.5, air=2.5, gravity=0.6, quality=6)
    relax(ob, 1, 0.4)
    b2 = Piece("bottom_ballgown.band", "skirt", "bottom")
    band(b2, s, lambda a: WAIST + 0.005, 0.075, 0.012, 0.024)
    b2.finish()
    return ob


def bottom_petals():
    """Three rows of big petals over a short full slip."""
    s = satin()
    b = Piece("bottom_petals.skirt", "skirt", "bottom")

    def slip(u, v):
        a = TAU * u
        z = lerp(WAIST, -1.62, v)
        r = 0.02 + 0.17 * ease(0, 1, v) ** 0.8 + 0.010 * v * math.sin(a * 14)
        w, d, y = torso(max(z, -1.12))
        return Vector((-math.sin(a) * (w + r), math.cos(a) * (d + r) + y, z))
    b.grid(slip, 84, 14, s)

    def layer(n, z0, L, room, lift, phase):
        for i in range(n):
            a0 = TAU * (i + phase) / n
            q = noise.noise(Vector((i * 3.7, n, z0 * 9)))
            half = TAU / n / 2 * 1.62

            def fn(u, v, a0=a0, q=q, half=half, i=i):
                x = u * 2 - 1
                t = 1 - (1 - v) ** 1.8
                k = 1.0 if t < 0.5 else max(0.0, 1 - ((t - 0.5) / 0.5) ** 2.3) ** 0.5
                a = a0 + x * half * lerp(0.88, 1.0, ease(0, 0.5, t)) * max(k, 0.02)
                z = z0 - L * (1 + 0.07 * q) * t
                w, d, y = torso(max(z, -1.12))
                full = 0.02 + 0.17 * ease(0, 1, clamp((WAIST - z) / 0.82)) ** 0.8
                r = full + room + 0.004 * (i % 2) + lift * (1 + 0.3 * q) * t ** 1.7 + 0.022 * (1 - x * x) * math.sin(math.pi * min(1, t)) - 0.004 * math.exp(-(x / 0.12) ** 2) * (1 - 0.6 * t) - 0.012 * abs(x) ** 3
                return Vector((-math.sin(a) * (w + r), math.cos(a) * (d + r) + y, z))
            b.grid(fn, 12, 15, s, closed=False)
    layer(9, -1.20, 0.52, 0.012, 0.05, 0.0)
    layer(9, -0.98, 0.50, 0.024, 0.06, 0.5)
    layer(8, WAIST + 0.01, 0.46, 0.030, 0.07, 0.25)
    band(b, s, lambda a: WAIST + 0.005, 0.06, 0.014, 0.030)
    ob = b.finish()
    ob["both"] = 1
    return ob


def bottom_tail():
    """A mermaid's tail as a skirt: scales down to the knees, where the wide soft fin opens (further down nobody saw it: the picture ends at the knees)."""
    sc = material("Scales (chosen colour)", "#EAEAEA", tint=True, rough=0.35, spec=0.5, bump=("scales", 0.050, 0.45))
    f = material("Fin (chosen colour)", "#C6C6C6", tint=True, rough=0.45, spec=0.4, sheen=0.2)      # (it faces the light more than the scales do)
    s = satin()
    b = Piece("bottom_tail.tail", "skirt", "bottom")
    W = [(0.80, 0.300), (1.0, 0.356), (1.14, 0.372), (1.30, 0.365), (1.45, 0.340), (1.58, 0.318)]
    D = [(0.80, 0.18), (1.0, 0.215), (1.2, 0.232), (1.45, 0.205), (1.58, 0.185)]

    def body(u, v):
        a = TAU * u
        z = lerp(WAIST + 0.01, -1.58, v)
        r = 0.026
        p = round_at(max(z, -0.8), a, 0) if False else None
        w, d = curve(W, -z) + r, curve(D, -z) + r
        x, y = -math.sin(a), math.cos(a)
        k = 2 / 2.2
        return Vector((math.copysign(abs(x) ** k, x) * w, math.copysign(abs(y) ** k, y) * d + 0.006, z))
    b.grid(body, 48, 26, sc)
    # the fin opens all round, like a flounce: long to the sides, a notch in the middle in front and behind, ribbed
    def fin(u, v):
        a = TAU * u
        side = abs(math.sin(a))
        rib = math.cos(a * 34)
        L = 0.20 + 0.34 * side ** 1.3 - 0.05 * math.exp(-(side / 0.16) ** 2) + 0.012 * rib
        out = 0.05 + 0.22 * side ** 1.6
        r = v ** 1.25
        w, d = curve(W, 1.50) + 0.034, curve(D, 1.50) + 0.034
        x, y = -math.sin(a), math.cos(a)
        k = 2 / 2.2
        wave = 0.030 * math.sin(a * 6 + 0.6) * v ** 1.5 + 0.007 * rib * ease(0.05, 0.4, v)
        return Vector((math.copysign(abs(x) ** k, x) * (w + out * r + wave), math.copysign(abs(y) ** k, y) * (d + (0.09 + 0.03 * side) * r + wave) + 0.006,
                       -1.49 - L * (v - 0.22 * side * v ** 2)))
    b.grid(fin, 204, 12, f, cap1="in")
    band(b, s, lambda a: WAIST + 0.005 - 0.05 * front(a) ** 2, 0.06, 0.014, 0.026)
    ob = b.finish()
    ob["both"] = 1
    return ob


def bottom_hero():
    """A short pleated skirt with a white belt and a square gold buckle."""
    j = material("Twill (chosen colour)", "#CECECE", tint=True, rough=0.7, sheen=0.3, bump=("weave", 0.008, 0.12))
    w = material("White leather", "#F0EEEA", rough=0.45, spec=0.5)
    g = material("Gold", "#E8B23A", rough=0.28, metal=1.0)
    b = Piece("bottom_hero.skirt", "skirt", "bottom")
    N = 18

    def pleats(u, v):
        t = u * N
        f = t - math.floor(t)
        # a knife pleat: a long flat face, then a quick fold back under the next one
        k = f / 0.78 if f < 0.78 else 1 - (f - 0.78) / 0.22
        over = f if f < 0.78 else 0.78 - (f - 0.78) * 0.9
        a = TAU * (math.floor(t) + over + 0.05) / N
        z = lerp(WAIST, -1.42, v)
        wd, d, y = torso(max(z, -1.12))
        r = 0.022 + 0.15 * v ** 1.05 + 0.030 * k * ease(0, 0.25, v) * lerp(0.6, 1.1, v)
        return Vector((-math.sin(a) * (wd + r), math.cos(a) * (d + r) + y, z))
    b.grid(pleats, N * 9, 16, j, cap1="in")
    band(b, w, lambda a: WAIST + 0.005, 0.085, 0.014, 0.026)

    def buckle(k0, k1):
        o = [(-0.062, -0.048), (0.062, -0.048), (0.062, 0.048), (-0.062, 0.048)]
        return o
    path = []
    for i in range(24):
        t = i / 24 * 4
        q = int(t)
        c = [(-0.058, -0.050), (0.058, -0.050), (0.058, 0.050), (-0.058, 0.050)]
        p0, p1 = c[q], c[(q + 1) % 4]
        x, z = lerp(p0[0], p1[0], t - q), lerp(p0[1], p1[1], t - q)
        wd, d, y = torso(WAIST)
        path.append(Vector((x, y - (d + 0.052) * (1 - (abs(x) / 0.36) ** 2) ** 0.5, WAIST + 0.005 + z)))
    b.tube(path, 0.0125, g, 8, closed=True)
    return b.finish()


def bottom_tutu():
    """A full short skirt of net: three soft frills, each a little longer than the one above and well inside it."""
    n = material("Net (chosen colour)", "#DEDEDE", tint=True, rough=0.8, sheen=0.5)
    s = satin()
    b = Piece("bottom_tutu.skirt", "skirt", "bottom")
    N = 17                                          # waves round the hem
    for k in range(3):                              # from the longest, innermost one out
        end, out = ((-1.44, 0.235), (-1.345, 0.300), (-1.24, 0.365))[k]

        def ring(u, v, k=k, out=out, end=end):
            a = TAU * u
            z = lerp(WAIST - 0.01, end, v)
            w, d, y = torso(max(z, -1.1))
            q = math.sin(N * a + 0.8 * math.sin(a * 4 + k) + k * math.pi / 1.5)
            f = ease(0.05, 0.75, v)
            r = 0.022 + 0.004 * k + out * math.sin(math.pi / 2 * v ** 0.62) + (0.024 * q + 0.008 * math.sin(a * 5 + 2 * k)) * f
            return Vector((-math.sin(a) * (w + r), math.cos(a) * (d + r) + y, z + 0.010 * q * f))
        b.grid(ring, N * 8, 9, n, cap1="in")
    band(b, s, lambda a: WAIST + 0.005, 0.06, 0.013, 0.026)
    ob = b.finish()
    ob["both"] = 1
    return ob


def bottom_winter():
    """A wool skirt cut on the round, with a fleece hem."""
    wo = material("Wool (chosen colour)", "#C9C9C9", tint=True, rough=0.95, sheen=0.7, bump=("weave", 0.022, 0.35))
    fl = material("Fleece", "#F3EFE8", rough=1.0, sheen=0.6, bump=("fleece", 0.030, 0.9))
    b = Piece("bottom_winter.skirt", "skirt", "bottom")
    cone(b, wo, 1.02, 0.022, 0.66, 150, 26, cap1=None)
    n0 = len(b.v)
    ob = b.finish()
    fall(ob, 40, hips=0.03, stiff=0.6, bend=2.0, air=2.0, gravity=0.8, quality=6)
    relax(ob, 2, 0.5)
    # the fleece follows the hem the cloth came to
    rim = [ob.data.vertices[i].co.copy() for i in range(26 * 150, 27 * 150)]
    path = [rim[i] for i in range(0, 150, 1)]
    h = Piece("bottom_winter.hem", "skirt", "bottom")
    h.tube(path, lambda t: 0.048 * (1 + 0.05 * math.sin(t * TAU * 23)), fl, 10, closed=True, up=(0, 0, 1))
    h.finish()
    w = Piece("bottom_winter.band", "skirt", "bottom")
    band(w, wo, lambda a: WAIST + 0.005, 0.075, 0.013, 0.026)
    w.finish()
    return ob


ALL = [bottom_ballgown, bottom_petals, bottom_tail, bottom_hero, bottom_tutu, bottom_winter]
