"""The field: two old cherry trees facing each other over long grass in the wind, a trodden way between them; more trees, hills and a white
mountain far off. Everything is painted at its corners (colour runs from a blade's foot to its tip), as the game draws it."""
import math
import os
import random
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import pk
from pk import TAU, Vector, lerp, noise, srgb

TREE = 5.25              # either tree's middle from the field's
WIND = Vector((1.0, 0.12, 0.0)).normalized()


def mix(a, b, t):
    a, b = srgb(a) if isinstance(a, str) else a, srgb(b) if isinstance(b, str) else b
    t = max(0.0, min(1.0, t))
    return tuple(x + (y - x) * t for x, y in zip(a, b))


class Paint:
    """Corners with a colour each (light, not paint) and, if given, a normal of their own (a crown is lit as one round thing)."""

    def __init__(self, name):
        self.name, self.v, self.c, self.n, self.f = name, [], [], [], []

    def add(self, verts, colours, faces, normals=None):
        k = len(self.v)
        self.v += [tuple(p) for p in verts]
        self.c += [srgb(c) if isinstance(c, str) else tuple(c) for c in colours]
        self.n += [tuple(n) for n in normals] if normals else [(0, 0, 0)] * len(verts)
        self.f += [tuple(k + i for i in q) for q in faces]

    def tube(self, path, rad, colour, around=10, cap=True):
        """colour(t, side) or one; closed at its end."""
        path = [Vector(p) for p in path]
        n, prev = len(path), None
        V, C = [], []
        for i, p in enumerate(path):
            d = (path[min(n - 1, i + 1)] - path[max(0, i - 1)]).normalized()
            ref = prev if prev is not None else (Vector((0, -1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0)))
            s = d.cross(ref).normalized()
            u = s.cross(d).normalized()
            prev = u
            for k in range(around):
                a = TAU * k / around
                r = rad[i] * (1 + 0.10 * noise.noise(p * 2.3 + Vector((math.cos(a), math.sin(a), 0)) * 1.4))
                V.append(p + s * (math.cos(a) * r) + u * (math.sin(a) * r))
                C.append(colour(i / (n - 1), a, V[-1]) if callable(colour) else colour)
        F = [(i * around + k, i * around + (k + 1) % around, (i + 1) * around + (k + 1) % around, (i + 1) * around + k) for i in range(n - 1) for k in range(around)]
        if cap:
            V.append(path[-1])
            C.append(C[-1])
            F += [((n - 1) * around + k, (n - 1) * around + (k + 1) % around, len(V) - 1) for k in range(around)]
        self.add(V, C, F)

    def finish(self, smooth=True):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(self.v, [], self.f)
        a = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        a.data.foreach_set("color", np.concatenate([np.array(self.c), np.ones((len(self.c), 1))], 1).ravel())
        me.polygons.foreach_set("use_smooth", [smooth] * len(self.f))
        me.update()
        N = np.array(self.n)
        if N.any():
            own = np.array([v.normal[:] for v in me.vertices])
            N = np.where(np.abs(N).sum(1, keepdims=True) > 0, N, own)
            me.normals_split_custom_set_from_vertices([tuple(q) for q in N])
        me.materials.append(stuff())
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def stuff(name="Painted", rough=0.95, spec=0.08):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    a = nt.nodes.new("ShaderNodeVertexColor")
    a.layer_name = "Col"
    nt.links.new(a.outputs[0], p.inputs["Base Color"])
    p.inputs["Roughness"].default_value, p.inputs["Specular IOR Level"].default_value = rough, spec
    return m


# ------------------------------------------------------------------------------------------------ the ground

def height(x, y):
    """The field's own rise and fall; level where the two walk."""
    r = math.hypot(x * 1.15, y * 0.75)
    k = pk.ease(3.0, 16.0, r)
    big = 0.9 * noise.noise(Vector((x * 0.045, y * 0.045, 1.7))) + 0.25 * noise.noise(Vector((x * 0.16, y * 0.16, 5.0)))
    return k * (big + 0.0022 * max(0.0, r - 8) ** 1.5) + 0.03 * noise.noise(Vector((x * 0.8, y * 0.8, 9.0))) * pk.ease(1.0, 3.0, abs(x))


def way(x, y):
    """How trodden it is here (1 the way between the trees, 0 the long grass)."""
    w = 1.42 + 0.22 * noise.noise(Vector((y * 0.42, 3.3, 0))) + 0.30 * pk.ease(3.4, 5.2, abs(y))
    c = 0.12 * noise.noise(Vector((y * 0.30, 8.1, 0)))
    side = 1 - pk.ease(w - 0.30, w + 0.42, abs(x - c))
    return side * (1 - pk.ease(TREE + 0.9, TREE + 2.2, abs(y)))


SHORT, SHORT2, EARTH = "#8FB552", "#B4C866", "#C9A973"
LONG_LOW, LONG_TOP, GOLD = "#5E8F3C", "#B9C75E", "#E4D27E"


def ground_colour(x, y):
    n = 0.5 + 0.5 * noise.noise(Vector((x * 0.9, y * 0.9, 2.0)))
    m = 0.5 + 0.5 * noise.noise(Vector((x * 0.32, y * 0.32, 7.0)))
    t = way(x, y)
    path = mix(mix(SHORT, SHORT2, n), EARTH, 0.55 * pk.ease(0.50, 0.95, 0.55 * n + 0.6 * t - 0.25 * m) * pk.ease(1.0, 0.1, abs(x)))
    far = mix(mix(LONG_LOW, LONG_TOP, 0.25 + 0.5 * m), GOLD, 0.35 * pk.ease(10, 40, math.hypot(x, y)) + 0.25 * m)
    return mix(far, path, t)


def ground(p):
    xs = sorted({round(s * v, 3) for s in (-1, 1) for v in [0, .3, .6, .9, 1.2, 1.5, 1.8, 2.2, 2.7, 3.3, 4, 5, 6.2, 7.6, 9.5, 12, 15, 19, 24, 31, 40, 52, 70, 95]})
    ys = sorted({round(s * v, 3) for s in (-1, 1) for v in [0, .4, .8, 1.2, 1.6, 2, 2.4, 2.8, 3.2, 3.6, 4, 4.4, 4.8, 5.2, 5.7, 6.3, 7, 8, 9.5, 11.5, 14, 17, 21, 26, 33, 42, 55, 72, 95]})
    V = [(x, y, height(x, y)) for y in ys for x in xs]
    C = [ground_colour(x, y) for y in ys for x in xs]
    n = len(xs)
    p.add(V, C, [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(len(ys) - 1) for i in range(n - 1)])


# ------------------------------------------------------------------------------------------------ what grows

def blade(p, at, h, w, turn, bend, low, top, plume=0.0):
    """One blade: a strip that narrows, bent by the wind; a plume makes its top broad and pale."""
    side = Vector((math.cos(turn), math.sin(turn), 0)) * w
    d = (WIND * bend + Vector((math.cos(turn * 3.1), math.sin(turn * 3.1), 0)) * 0.10)
    up = Vector((0, 0, 1))
    mid, tip = at + up * (h * 0.55) + d * (h * 0.22), at + up * (h * (1 - 0.22 * bend)) + d * h * 0.72
    n = (up + Vector((0, 0, 0.4))).normalized()
    if plume:
        q = at + up * (h * 0.80) + d * h * 0.42
        s2 = side * plume
        p.add([at - side * 0.6, at + side * 0.6, q - side * 0.35, q + side * 0.35, q + (tip - q) * 0.45 - s2, q + (tip - q) * 0.45 + s2, tip], [low, low, mix(low, top, 0.7), mix(low, top, 0.7), top, top, mix(top, "#FFFFFF", 0.3)],
              [(0, 1, 3, 2), (2, 3, 5, 4), (4, 5, 6)], [n] * 7)
    else:
        p.add([at - side, at + side, mid - side * 0.8, mid + side * 0.8, tip], [low, low, mix(low, top, 0.55), mix(low, top, 0.55), top], [(0, 1, 3, 2), (2, 3, 4)], [n] * 5)


def tuft(p, x, y, h, rnd, blades=6, gold=0.3, plumes=0.0):
    z = height(x, y) - 0.02
    m = 0.5 + 0.5 * noise.noise(Vector((x * 0.32, y * 0.32, 7.0)))
    low = mix(LONG_LOW, "#4C7A34", rnd.random() * 0.7)
    for i in range(blades):
        a = rnd.uniform(0, TAU)
        r = 0.10 * h / 0.4 * math.sqrt(rnd.random())
        top = mix(mix(LONG_TOP, GOLD, gold * (0.4 + 0.9 * m) + rnd.uniform(-0.1, 0.25)), "#7FA94A", 0.3 * rnd.random())
        pl = rnd.random() < plumes
        blade(p, Vector((x + math.cos(a) * r, y + math.sin(a) * r, z)), h * rnd.uniform(0.72, 1.12) * (1.18 if pl else 1), 0.013 + 0.014 * h, rnd.uniform(-0.7, 0.7), rnd.uniform(0.35, 0.75), low, "#F6E9CF" if pl else top, 1.35 if pl else 0)


def grass(p, seed=5, k=1.0):
    rnd = random.Random(seed)
    # long, thick beside the way, thinner further off (each one bigger there)
    for r0, r1, n, hh, bl in ((0.0, 5.2, int(1500 * k), 0.40, 6), (5.2, 10.5, int(1050 * k), 0.56, 6), (10.5, 24.0, int(900 * k), 0.85, 5)):
        made = 0
        while made < n:
            x, y = rnd.uniform(-r1, r1), rnd.uniform(-r1 - 4, r1 + 4)
            d = max(abs(x), abs(y) - 4)
            if not r0 <= d < r1:
                continue
            t = way(x, y)
            if t > 0.55 or rnd.random() < t * 1.6:
                continue
            made += 1
            h = hh * (0.62 + 0.5 * (0.5 + 0.5 * noise.noise(Vector((x * 0.5, y * 0.5, 4))))) * (1 - 0.45 * pk.ease(0.0, 0.5, t))
            tuft(p, x, y, h, rnd, bl, 0.35, 0.10 if d > 1.9 else 0.03)
    # short tufts on the way
    for _ in range(int(420 * k)):
        x, y = rnd.uniform(-1.8, 1.8), rnd.uniform(-TREE - 1, TREE + 1)
        if way(x, y) < 0.5 or abs(x) < 0.75 and rnd.random() < 0.72:
            continue
        z = height(x, y) - 0.005
        for i in range(4):
            blade(p, Vector((x + rnd.uniform(-0.05, 0.05), y + rnd.uniform(-0.05, 0.05), z)), rnd.uniform(0.045, 0.10), 0.009, rnd.uniform(-1, 1), 0.4, SHORT, mix(SHORT2, GOLD, 0.25), 0)


def flowers(p, seed=8):
    """Red ones in drifts, a few white: a stalk and five petals."""
    rnd = random.Random(seed)
    spots = [(-2.7, 1.8), (-3.8, 3.4), (2.6, 3.2), (3.3, 0.9), (-2.4, -1.6), (2.9, -2.4), (4.6, 5.0), (-5.0, 6.0), (-4.4, 0.2), (5.4, 2.6)]
    for k, (cx, cy) in enumerate(spots):
        for i in range(17):
            x, y = cx + rnd.gauss(0, 0.55), cy + rnd.gauss(0, 0.62)
            if way(x, y) > 0.35:
                continue
            c, c2 = ("#E8433A", "#FF7A55") if k % 4 != 3 else ("#FFF4E6", "#FFFFFF")
            h = rnd.uniform(0.30, 0.50)
            at = Vector((x, y, height(x, y)))
            top = at + Vector((0, 0, h)) + WIND * h * 0.22
            s = Vector((0.006, 0, 0))
            p.add([at - s, at + s, top + s, top - s], ["#4C7A34"] * 2 + ["#7FA94A"] * 2, [(0, 1, 2, 3)], [(0, 0, 1)] * 4)
            r = rnd.uniform(0.045, 0.062)
            tilt = pk.Matrix.Rotation(rnd.uniform(0.2, 0.9), 3, "X") @ pk.Matrix.Rotation(rnd.uniform(0, TAU), 3, "Z")
            for q in range(5):
                a = TAU * q / 5
                d, e = tilt @ Vector((math.cos(a), math.sin(a), 0.25)), tilt @ Vector((-math.sin(a), math.cos(a), 0))
                p.add([top, top + d * r * 0.6 - e * r * 0.42, top + d * r, top + d * r * 0.6 + e * r * 0.42], [c, c, c2, c], [(0, 1, 2, 3)], [(0, -0.3, 0.95)] * 4)


PINK = ("#F58FB2", "#FBAFC8", "#FFCEDD", "#FFE6EC")


def clump(p, at, R, rnd, petals, shade, crown):
    """A cushion of blossom: a soft lump, then petals standing off it; all lit as part of the whole crown."""
    import bmesh
    at = Vector(at)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
    V, C, N = [], [], []
    sd = Vector((rnd.uniform(0, 50), 0, 0))

    def look(q, up, light):
        n = (q - crown[0])
        n = Vector((n.x / crown[1].x ** 2, n.y / crown[1].y ** 2, n.z / crown[1].z ** 2)).normalized()
        n = (n * 0.55 + up * 0.75).normalized()
        t = 0.5 + 0.42 * up.z + 0.16 * (q.z - crown[0].z) / crown[1].z + light
        c = mix(PINK[0], PINK[1], t * 2.2) if t < 0.45 else mix(PINK[1], PINK[2], (t - 0.45) * 2.6) if t < 0.83 else mix(PINK[2], PINK[3], (t - 0.83) * 4)
        return n, mix(c, "#D9688F", shade * max(0.0, 0.55 - t) * 1.5)
    for v in bm.verts:
        d = v.co.normalized()
        q = at + Vector((d.x * R.x, d.y * R.y, d.z * R.z)) * (0.94 + 0.16 * noise.noise(d * 1.7 + sd))
        n, c = look(q, d, -0.08)
        V.append(q); C.append(c); N.append(n)
    bm.verts.index_update()
    p.add(V, C, [tuple(v.index for v in f.verts) for f in bm.faces], N)
    bm.free()
    for _ in range(petals):
        a, e = rnd.uniform(0, TAU), math.asin(rnd.uniform(-0.95, 1))
        d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
        q = at + Vector((d.x * R.x, d.y * R.y, d.z * R.z)) * rnd.uniform(0.93, 1.10)
        s = rnd.uniform(0.055, 0.105) * (0.7 + 0.5 * R.x)
        t1 = d.orthogonal().normalized()
        t1 = (pk.Matrix.Rotation(rnd.uniform(0, TAU), 3, d) @ t1 + d * rnd.uniform(-0.45, 0.55)).normalized()
        t2 = d.cross(t1).normalized()
        n, c = look(q, d, rnd.uniform(-0.05, 0.22))
        c2 = mix(c, "#FFFFFF", 0.25)
        p.add([q - t1 * s, q + t2 * s * 0.72, q + t1 * s, q - t2 * s * 0.72], [c, c, c2, c], [(0, 1, 2, 3)], [n] * 4)


def cherry(wood, bloom, foot, size, seed, lean=(0.2, 0.0), fine=1.0, low=2.15):
    """An old tree: a thick turning trunk, boughs that reach out level, cushions of blossom along them."""
    rnd = random.Random(seed)
    foot = Vector((foot[0], foot[1], height(foot[0], foot[1]) - 0.06))
    L = Vector((lean[0], lean[1], 0))

    def bark(t, a, q):
        n = 0.5 + 0.5 * noise.noise(Vector((q.x * 5, q.y * 5, q.z * 1.3)))
        return mix(mix("#5B3B3A", "#7C5249", n), "#A9766A", 0.45 * max(0.0, math.cos(a)) * n)
    top = foot + L * 1.0 * size + Vector((0, 0, 1.75 * size))
    trunk = [foot, foot + Vector((0.02, 0, 0.16 * size)), foot + L * 0.18 * size + Vector((-0.05, 0.02, 0.62 * size)), foot + L * 0.55 * size + Vector((0.03, 0, 1.18 * size)), top]
    wood.tube(trunk, [q * size for q in (0.46, 0.33, 0.25, 0.23, 0.24)], bark, 12 if fine > 0.5 else 7, cap=True)
    for k in range(5 if fine > 0.5 else 0):    # roots
        a = TAU * k / 5 + 0.4 + rnd.uniform(-0.2, 0.2)
        d = Vector((math.cos(a), math.sin(a), 0))
        wood.tube([foot + d * 0.16 * size + Vector((0, 0, 0.30 * size)), foot + d * 0.40 * size + Vector((0, 0, 0.12 * size)), foot + d * 0.78 * size + Vector((0, 0, -0.02))], [0.13 * size, 0.10 * size, 0.03 * size], bark, 7)
    crown = (top + Vector((0, 0, 1.15 * size)), Vector((2.7 * size, 2.5 * size, 1.6 * size)))
    pads = []
    n = 8 if fine > 0.5 else 5
    for k in range(n):
        a = TAU * k / n + rnd.uniform(-0.25, 0.25)
        up = (0.55, 0.95, 0.35, 0.75)[k % 4]
        d = Vector((math.cos(a), math.sin(a), 0))
        ln = size * rnd.uniform(1.65, 2.35) * (0.8 if up > 0.8 else 1)
        q1, q2, q3 = top + d * ln * 0.35 + Vector((0, 0, ln * 0.22 * up + 0.06)), top + d * ln * 0.70 + Vector((0, 0, ln * (0.42 * up))), top + d * ln + Vector((0, 0, ln * 0.50 * up - 0.10))
        wood.tube([top - Vector((0, 0, 0.12 * size)), q1, q2, q3], [q * size for q in (0.16, 0.105, 0.065, 0.02)], bark, 8 if fine > 0.5 else 5)
        pads += [(q3, 0.80), (q2 + Vector((0, 0, 0.25 * size)), 0.72), (q3 + d * 0.35 * size + Vector((0, 0, -0.18 * size)), 0.58)]
        if fine > 0.5:
            s = Vector((-d.y, d.x, 0)) * (1 if k % 2 else -1)
            q4 = q2 + s * 0.75 * size + Vector((0, 0, 0.10 * size))
            wood.tube([q2, q2.lerp(q4, 0.5) + Vector((0, 0, 0.05)), q4], [0.05 * size, 0.035 * size, 0.012 * size], bark, 6)
            pads.append((q4, 0.62))
    pads += [(top + Vector((rnd.uniform(-0.5, 0.5), rnd.uniform(-0.5, 0.5), rnd.uniform(1.2, 1.9))) * size, 0.95) for _ in range(4)]
    for q, r in pads:
        r *= size * rnd.uniform(0.88, 1.12)
        q = Vector((q.x, q.y, max(q.z, foot.z + low * size + 0.3 * r)))
        clump(bloom, q, Vector((r, r * 0.95, r * 0.60)), rnd, int(150 * fine), 1.0, crown)


def far(p, seed=2):
    """Hills one behind the other into the haze, the white mountain, a line of dark trees at their foot."""
    HAZE = "#F3D9CF"
    rows = ((95, 7, "#8FAF62", 0.12, 3), (150, 17, "#7FA57A", 0.30, 11), (230, 36, "#7E9FA3", 0.48, 19), (330, 58, "#8D9DBB", 0.62, 31))
    for r, h, c, hz, sd in rows:
        n = 120
        V, C = [], []
        for i in range(n + 1):
            a = TAU * i / n
            d = Vector((math.sin(a), math.cos(a), 0))
            e = h * (0.42 + 0.75 * abs(noise.noise(Vector((math.cos(a) * 2.6 + sd, math.sin(a) * 2.6, 0)))) + 0.22 * noise.noise(Vector((math.cos(a) * 7 + sd, math.sin(a) * 7, 0))))
            for k, (o, z) in enumerate(((0, -4), (0.02, e * 0.45), (0.05, e))):
                V.append(d * (r * (1 + o)) + Vector((0, 0, z)))
                C.append(mix(mix(c, "#FFFFFF", 0.05 * k), HAZE, hz + (0.22 if k == 0 else 0.10 if k == 1 else 0)))
        p.add(V, C, [(i * 3 + k, i * 3 + k + 1, i * 3 + 3 + k + 1, i * 3 + 3 + k) for i in range(n) for k in range(2)], [(0, 0, 1)] * len(V))
    # the mountain, ahead and a little to the left
    V, C = [], []
    n, m = 40, 9
    mid = Vector((-150, 520, 0))
    for j in range(m + 1):
        t = j / m
        for i in range(n):
            a = TAU * i / n
            rr = 250 * (1 - t) ** 1.55 + 13
            q = 1 + 0.05 * noise.noise(Vector((math.cos(a) * 3, math.sin(a) * 3, t * 3)))
            V.append(mid + Vector((math.cos(a) * rr * q, math.sin(a) * rr * 0.5 * q, 168 * t)))
            snow = pk.ease(0.50, 0.60, t + 0.10 * noise.noise(Vector((math.cos(a) * 6, math.sin(a) * 6, 1))))
            light = 0.5 - 0.5 * math.cos(a)
            C.append(mix(mix(mix("#7F8FB8", "#9AA3C4", light), mix("#D9DDF0", "#FFFFFF", light), snow), HAZE, 0.62 - 0.42 * t))
    p.add(V, C, [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(m) for i in range(n)], [(0, 0, 1)] * len(V))


def petals_about(p, seed=6, air=70):
    rnd = random.Random(seed)
    def one(q, s, T):
        c = PINK[rnd.randrange(1, 4)]
        a, e = T @ Vector((s, 0, 0)), T @ Vector((0, s * 0.62, 0))
        p.add([q - a, q + e, q + a, q - e], [c] * 4, [(0, 1, 2, 3)], [(0, 0, 1)] * 4)
    for _ in range(620):
        x, y = rnd.gauss(0, 1.5), rnd.uniform(-TREE - 1.5, TREE + 1.5)
        if rnd.random() < 0.55:
            y = math.copysign(abs(rnd.gauss(TREE, 1.4)), rnd.random() - 0.5)
        one(Vector((x, y, height(x, y) + 0.012)), rnd.uniform(0.020, 0.036), pk.Matrix.Rotation(rnd.uniform(0, TAU), 3, "Z") @ pk.Matrix.Rotation(rnd.uniform(-0.3, 0.3), 3, "X"))
    for _ in range(air):
        one(Vector((rnd.uniform(-3.6, 3.6), rnd.uniform(-0.6, 7.0), rnd.uniform(0.2, 3.2))), rnd.uniform(0.020, 0.036), pk.Euler((rnd.uniform(0, 6), rnd.uniform(0, 6), rnd.uniform(0, 6))).to_matrix())


def build(k=1.0):
    g = Paint("Ground"); ground(g); g.finish()
    q = Paint("Grass"); grass(q, k=k); flowers(q); q.finish()
    w, b = Paint("Wood"), Paint("Blossom")
    cherry(w, b, (0.10, TREE), 1.0, 4, (0.10, 0.05))
    cherry(w, b, (-0.10, -TREE), 1.0, 12, (-0.12, -0.05))
    for i, (x, y, s) in enumerate(((-8.5, 10.0, 1.05), (8.2, 12.5, 1.15), (-15, 21, 1.4), (4.5, 25, 1.35), (17, 24, 1.5), (-5.0, 33, 1.5), (-27, 30, 1.6), (12, 40, 1.7), (30, 38, 1.8), (-17, 45, 1.8), (-9.5, -8, 1.1), (9.5, -11, 1.2), (-6, -24, 1.4), (15, -26, 1.5))):
        cherry(w, b, (x, y), s, 20 + i, (0.25 * (-1) ** i, 0.0), 0.32 if i > 1 else 0.5, 1.9)
    w.finish(); b.finish()
    f = Paint("Far"); far(f); f.finish()
    a = Paint("Petals"); petals_about(a); a.finish()


def sky():
    """Peach low down, blue above, long soft clouds drawn out by the wind."""
    nt, bg, ramp = pk.world("#FFE0C4", "#6FB4EC", 1.0)
    e = ramp.color_ramp.elements
    e[1].position = 0.50
    m = e.new(0.12); m.color = (*srgb("#FFD9CB"), 1)
    m = e.new(0.26); m.color = (*srgb("#BFDDF0"), 1)
    tc = next(n for n in nt.nodes if n.type == "TEX_COORD")
    mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1.0, 1.0, 6.5)
    nt.links.new(tc.outputs["Generated"], mp.inputs[0])
    n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = 2.1, 6
    nt.links.new(mp.outputs[0], n.inputs["Vector"])
    r = nt.nodes.new("ShaderNodeValToRGB")
    r.color_ramp.elements[0].position, r.color_ramp.elements[1].position = 0.50, 0.66
    nt.links.new(n.outputs[0], r.inputs[0])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
    mx.inputs["B"].default_value = (*srgb("#FFF3EA"), 1)
    nt.links.new(ramp.outputs[0], mx.inputs["A"])
    nt.links.new(r.outputs[0], mx.inputs["Factor"])
    nt.links.new(mx.outputs["Result"], bg.inputs[0])


def light():
    sky()
    pk.sun((-0.72, 0.30, 0.46), 4.6, "#FFD9A0", 1.6)


EYE, LOOK, FOV = (0.86, -1.98, 1.52), (0.18, 1.2, 1.05), 48

if __name__ == "__main__":
    import hall
    args = sys.argv[sys.argv.index("--") + 1:]
    pk.clear()
    build()
    light()
    hall.fight("--empty" not in args)
    # they stand where they'd stand in a bout: a little this side of the middle
    pk.camera(EYE, LOOK, FOV)
    if "--wide" in args:
        pk.camera((8.5, -7.5, 3.4), (-0.6, 1.5, 1.5), 48)
    part = float(args[args.index("--part") + 1]) if "--part" in args else 1.0
    n = int(args[args.index("--samples") + 1]) if "--samples" in args else 128
    print("CORNERS", {o.name: len(o.data.vertices) for o in bpy.data.objects if o.type == "MESH"})
    pk.shoot(args[0], n, part, bounces=6, view="AgX", look="AgX - Punchy", exposure=0.7)
