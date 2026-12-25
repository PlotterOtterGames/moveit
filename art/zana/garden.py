"""The magic wood of Zana! (2026-12-25): modelled as code and rendered once an hour of the night, so that it costs the box one picture. Vrapo!'s paint and plants, richer: a tree somebody lives in, bellflower lamps,
flowers as tall as a child, a waterfall, a fairy castle far off.
    run.sh --garden --hour dusk|night|dawn [--layer back,front,ball] [--samples n] [--part 0.4] [--out dir]       then tools/zana/plates.py (glow, beams of light)
Stage coordinates (the game's, ZanaStage.cs): x right, y up, z away from the viewer, metres; the kids stand at 0, the ground there at y 0. Blender: (x, z, y). A model looks at us with its +z.
    back    everything behind the players' things          front   leaves and flowers at the corners nearest to the viewer, on nothing
    ball    a white and a black ball in the middle of it all: the light on everybody in the game (tools/zana/light.py)"""
import argparse
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree  # noqa: F401  (vk.tree_of makes one)
from mathutils.noise import noise

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import look  # noqa: E402
import plants  # noqa: E402
import vk  # noqa: E402
from shapes import ROUND, SHARP, TAU, UP, V, catmull, curve, limb, oval, petal, two  # noqa: E402
from vk import Cage, U, back, ease, mix  # noqa: E402

OUT = os.path.join(HERE, "out")
# the camera (ZanaStage.cs has the same numbers): how far, how high, how far down it looks, how much it sees from top to bottom
DISTANCE, EYE, PITCH, FOV = 7.8, 1.70, 3.8, 28.0
W, H = 2240, 1080
P = "Wood"                       # the one painted stuff
FRONT = []

HOURS = {
    # sky from the horizon up (how high, 0 .. 1: the picture's top is at 0.30); the light in it; the sun or moon: from where (to the right, up), colour, strength, how soft;
    # the air: its colour, how much of it lies on the farthest things; the lamps' strength; stars; clouds' paint
    "dusk": dict(sky=[(0.0, "#FFE3A6"), (0.07, "#FFC08E"), (0.16, "#F497A8"), (0.30, "#A97FD0"), (0.6, "#5E63B8")], world=0.92, sun=(-42, 34), sun_colour=(1.0, 0.70, 0.42), power=4.6, soft=6,
                 air=("#FFB9A0", 0.62), lamps=1.7, stars=0.0, cloud=("#C983B8", "#FFB79E", "#FFF0C8"), fill=((0.72, 0.70, 1.0), 260)),
    "night": dict(sky=[(0.0, "#6FD0E2"), (0.07, "#3F9CCB"), (0.16, "#2F69B4"), (0.30, "#2B3F94"), (0.6, "#1E2768")], world=0.80, sun=(34, 44), sun_colour=(0.55, 0.74, 1.0), power=2.5, soft=5,
                  air=("#4FA3CC", 0.62), lamps=5.0, stars=1.0, cloud=("#3A56A6", "#6C8FD6", "#C4DCFF"), fill=((0.50, 0.62, 1.0), 210)),
    "dawn": dict(sky=[(0.0, "#FFF3DC"), (0.07, "#FBE3E0"), (0.16, "#BFE8F4"), (0.30, "#77C4F0"), (0.6, "#4E9FE4")], world=1.00, sun=(-40, 46), sun_colour=(1.0, 0.91, 0.76), power=3.9, soft=6,
                 air=("#D8F0F4", 0.60), lamps=0.9, stars=0.0, cloud=("#CFC3EC", "#F7E6F0", "#FFFFFF"), fill=((0.90, 0.95, 1.0), 200)),
}

vk.RAMPS.update({
    "wleaf": [(0.0, "#14605F"), (0.34, "#1F8F6A"), (0.68, "#54C060"), (1.0, "#C2EE6C")], "wfar": [(0.0, "#2F8F8C"), (0.5, "#52B992"), (1.0, "#B4E59A")],
    "wpink": [(0.0, "#A23C8E"), (0.40, "#E2609E"), (0.75, "#FF97B4"), (1.0, "#FFD6CE")], "wviolet": [(0.0, "#4C3A9C"), (0.40, "#7F5BD0"), (0.75, "#B08CF0"), (1.0, "#E6CCFF")],
    "wtrunk": [(0.0, "#5B3550"), (0.45, "#90583F"), (1.0, "#D49A62")], "wrock": [(0.0, "#6D6BA0"), (0.5, "#A9A0C6"), (1.0, "#F0E3E6")],
})
vk.COLOURS.update({P: "#FFFFFF", "Lamp": "#FFD98A", "Window": "#FFC45A", "Water": "#FFFFFF", "Foam": "#FFFFFF", "Pool": "#FFFFFF", "Wood gold": "#FFC94F", "Wood cream": "#FFF3DE", "Wood door": "#E2586E", "Glow spot": "#BFFCEB", "Moon": "#FFF4D6", "Bell": "#FFFFFF"})
paint = lambda rule: vk.over(P, rule)


# ------------------------------------------------------------------------------------------------ the ground

def smooth(a, b, t):
    t = np.clip((t - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def cloud(x, y, seed=0):
    """Soft noise for whole fields at once, about -1 .. 1."""
    x, y = np.asarray(x, np.float64), np.asarray(y, np.float64)
    i, j = np.floor(x), np.floor(y)
    f, g = x - i, y - j
    f, g = f * f * f * (f * (f * 6 - 15) + 10), g * g * g * (g * (g * 6 - 15) + 10)

    def h(a, b):
        s = np.sin(a * 127.1 + b * 311.7 + seed * 74.7) * 43758.5453
        return (s - np.floor(s)) * 2 - 1
    return (h(i, j) * (1 - f) + h(i + 1, j) * f) * (1 - g) + (h(i, j + 1) * (1 - f) + h(i + 1, j + 1) * f) * g


def path_z(x):
    return -0.10 + 0.10 * np.sin(x * 0.55 + 0.6)


POOL = (-3.0, 10.6, 2.3, 1.9)          # the water under the fall: where, how wide, how deep


def rise(x, z):
    """How high the lawn is there."""
    knoll = 0.30 * np.exp(-((x / 2.6) ** 2 + ((z - 4.8) / 2.0) ** 2))
    far = 0.55 * smooth(4.5, 13.0, z)
    side = 0.38 * smooth(3.0, 7.0, np.abs(x)) * smooth(0.6, 3.5, z)
    y = knoll + far + side + 0.05 * cloud(x * 0.55, z * 0.55, 1) * smooth(0.8, 2.0, z)
    d = np.hypot((x - POOL[0]) / POOL[2], (z - POOL[1]) / POOL[3])
    return y + (0.12 - y) * (1 - smooth(0.92, 1.45, d))


def lawn(grass=("#56BE5C", "#A4E262", "#2F9C68"), sand=("#FFCB94", "#E89A6A")):
    x, z = np.meshgrid(np.linspace(-11, 11, 1400), np.concatenate([np.linspace(-4.2, 1.6, 620), np.linspace(1.61, 22, 420)]))
    d = np.abs(z - path_z(x)) - 0.40 + 0.055 * cloud(x * 2.6, z * 2.6, 7) + 0.022 * cloud(x * 8, z * 8, 3)       # < 0: on the path
    on = 1 - smooth(-0.012, 0.012, d)
    y = rise(x, z) - np.where(z < 3, 0.035 * (1 - smooth(-0.10, 0.03, d)), 0)
    g, g2, g3, s0, s1 = [np.array(vk.rgb(c)) for c in (*grass, *sand)]
    a = 0.5 + 0.55 * cloud(x * 0.62, z * 0.80, 11) + 0.18 * cloud(x * 1.9, z * 2.6, 12)                          # big soft patches: the light through the leaves
    c = g + (g2 - g) * smooth(0.42, 0.90, a)[..., None] + (g3 - g) * (0.85 * smooth(0.52, 0.02, a))[..., None]
    b = cloud(x * 21, z * 7.5, 21) * 0.6 + cloud(x * 37, z * 13, 22) * 0.4                                        # brushed upward, as painted grass
    c = c * (1 + 0.075 * b)[..., None]
    c = c + (g3 * 0.92 - c) * (0.62 * (1 - smooth(0.0, 0.11, d)) * (1 - on))[..., None]                           # the lawn's edge a little darker
    p = cloud(x * 9, z * 14, 31)
    q = s0 + (s1 - s0) * (0.45 * smooth(-0.14, 0.0, d) + 0.24 * smooth(0.1, 0.8, cloud(x * 1.4, z * 3.4, 5)))[..., None]
    q = q * (1 + 0.035 * p + 0.05 * smooth(0.72, 0.9, p))[..., None]
    c = c + (q - c) * on[..., None]
    c = np.where(c <= 0.04045, c / 12.92, ((np.clip(c, 0, 1) + 0.055) / 1.055) ** 2.4)
    nz, nx = x.shape
    me = bpy.data.meshes.new("Lawn")
    i = np.arange(nx * nz).reshape(nz, nx)
    F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4)
    me.vertices.add(nx * nz); me.vertices.foreach_set("co", np.stack([x, z, y], -1).astype(np.float32).reshape(-1))
    me.loops.add(F.size); me.loops.foreach_set("vertex_index", F.reshape(-1))
    me.polygons.add(len(F)); me.polygons.foreach_set("loop_start", np.arange(0, F.size, 4)); me.polygons.foreach_set("loop_total", np.full(len(F), 4))
    me.update(calc_edges=True)
    me.polygons.foreach_set("use_smooth", np.ones(len(F), bool))
    me.color_attributes.new("Paint", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.dstack([c, np.ones_like(x)]).astype(np.float32).reshape(-1))
    me.materials.append(vk.material(P, True))
    o = bpy.data.objects.new("Lawn", me)
    bpy.context.scene.collection.objects.link(o)


# ------------------------------------------------------------------------------------------------ things

def put(o, x, z, size=1.0, turn=0.0, y=None, front=False):
    o.matrix_world = Matrix.Translation((x, z, float(rise(np.float64(x), np.float64(z))) if y is None else y)) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Scale(size, 4)
    if front:
        FRONT.append(o)
    return o


def crowned(name, balls, y0, y1, stops, seed, trunk=None):
    p = Cage(name)
    if trunk:
        p.tube(*trunk, around=16, caps=False, paint=lambda q, n, i, j: vk.ramp("wtrunk", 0.12 + 0.8 * q.y / max(0.1, y0 * 1.15) + 0.06 * n.z))
    plants.crown(p, balls, y0, y1, seed, stops, sway=0.3, around=28, along=18, amp=0.03, own=0.42)
    return p.finish(1)


def tree(x, z, s, seed, stops="wleaf", tall=1.0):
    r = random.Random(seed)
    h = 2.0 * tall
    balls = [((0, h, 0), (1.02, 0.86, 1.0))]
    for i in range(6):
        a = TAU * i / 6 + r.uniform(-0.3, 0.3)
        balls.append(((math.cos(a) * 0.74, h - 0.28 + r.uniform(-0.14, 0.14), math.sin(a) * 0.62), (r.uniform(0.50, 0.64), r.uniform(0.44, 0.54), 0.58)))
    balls += [((r.uniform(-0.35, 0.0), h + 0.50, 0), (0.62, 0.52, 0.62)), ((r.uniform(0.25, 0.5), h + 0.34, 0.2), (0.50, 0.42, 0.5))]
    b = r.uniform(-0.18, 0.18)
    return put(crowned("Tree", balls, h - 0.95, h + 1.15, stops, seed, ([(0, -0.3, 0), (b, 0.45, 0), (-b * 0.6, 1.1, 0), (0, h - 0.2, 0)], [0.34, 0.20, 0.16, 0.14])), x, z, s, r.uniform(-180, 180))


class Skin:
    """The front of something already made: what is laid on it."""

    def __init__(self, *obs):
        bpy.context.view_layer.update()
        self.tree = vk.tree_of([vk.made(o) for o in obs])

    def at(self, x, y):
        hit = self.tree.ray_cast(U((x, y, 6.0)), Vector((0, 1, 0)))
        if hit[0] is None:
            hit = self.tree.find_nearest(U((x, y, 0.3)))
        p, n = back(hit[0]), back(hit[1])
        return p, n if n.z > 0 else -n

    def soft(self, x, y, r=0.05):
        p, _ = self.at(x, y)
        return p, sum((self.at(x + a, y + b)[1] for a, b in ((0, 0), (r, 0), (-r, 0), (0, r), (0, -r))), Vector()).normalized()

    def patch(self, p, outline, at, stuff, lift, dome):
        rows = []
        for r, up in ((1.0, -0.02), (0.97, lift), (0.80, lift + dome * 0.55), (0.45, lift + dome * 0.92), (0.0, lift + dome)):
            rows.append([tuple(q + n * up) for q, n in (self.soft(at[0] + x * r, at[1] + y * r) for x, y in (outline if r > 0 else [(0, 0)]))])
        p.rows(rows, stuff, cap0=False, cap1=False, out=lambda c: Vector((0, -1, 0)))

    def line(self, p, pts, wide, stuff, lift, closed=False):
        q = [tuple(a + n * lift) for a, n in (self.soft(x, y) for x, y in pts)]
        p.tube(q + (q[:2] if closed else []), wide, stuff, around=8, caps=not closed)


def home():
    """The tree somebody lives in: a leaning, winding trunk on toes of root, a round-topped door with a step, two round windows with light in them."""
    p = Cage("Home tree")
    C = catmull([V((0, -0.4, 0)), V((0.02, 0.0, 0)), V((0.10, 0.8, 0)), V((-0.06, 1.7, 0.05)), V((0.12, 2.7, 0)), V((0.42, 3.8, 0)), V((0.55, 4.8, 0))], 6)
    n, rows = 56, []
    for i, c in enumerate(C):
        t = i / (len(C) - 1)
        w = curve([(0, 1.35), (0.10, 1.10), (0.20, 0.80), (0.34, 0.66), (0.55, 0.62), (0.80, 0.72), (1, 0.90)], t)
        row = []
        for j in range(n):
            a = TAU * j / n
            tw = a + t * 2.6
            r = w * (1 + 0.34 * max(0.0, math.cos(3.0 * a + 0.5)) ** 2 * (1 - ease(t / 0.26)) + 0.075 * math.cos(6 * tw) + 0.035 * math.cos(13 * tw + 1))
            row.append((c.x + math.cos(a) * r, c.y, c.z + math.sin(a) * r * 0.92))
        rows.append(row)

    def bark(q, nn, i, j):
        t = i / (len(C) - 1)
        c = vk.ramp("wtrunk", 0.10 + 0.62 * (0.5 + 0.5 * math.cos(6 * (TAU * j / n + t * 2.6))) + 0.20 * t + 0.10 * nn.x)
        return mix(c, mix("#1F8F6A", "#A6DE5E", ease(nn.y)), 0.85 * ease((nn.y - 0.30 + 0.25 * noise(q * 2.0)) / 0.25))
    p.rows(rows, P, paint=paint(bark))
    trunk = p.finish(1)
    sk = Skin(trunk)
    arch = [(math.cos(math.pi * i / 16) * 0.27, 0.10 + math.sin(math.pi * i / 16) * 0.30) for i in range(17)] + [(-0.27 + 0.54 * i / 8, -0.36) for i in range(9)]
    d = Cage("Home frames")
    sk.patch(d, [(x * 1.20, y * 1.13 + 0.01) for x, y in arch], (0.0, 0.62), "Wood cream", 0.02, 0.03)
    windows = ((0.12, 1.74, 0.19), (-0.18, 2.50, 0.155))
    for x, y, r in windows:
        sk.patch(d, oval(r * 1.30, r * 1.30, 28), (x, y), "Wood cream", 0.015, 0.03)
    frames = d.finish(1)
    on = Skin(trunk, frames)
    d = Cage("Home door")
    on.patch(d, arch, (0.0, 0.62), "Wood door", 0.02, 0.02)
    for x in (-0.09, 0.09):
        on.line(d, [(x, y) for y in (0.32, 0.55, 0.78, 0.98)], 0.006, "Wood gold", 0.036)
    on.patch(d, oval(0.085, 0.085, 20), (0.0, 0.76), "Window", 0.045, 0.01)
    d.egg(tuple(on.at(-0.17, 0.58)[0] + V((0, 0, 0.055))), (0.028,) * 3, "Wood gold", around=12, along=8)
    for x, y, r in windows:
        on.patch(d, oval(r, r, 28), (x, y), "Window", 0.02, 0.02)
        for a in (0, math.pi / 2):
            on.line(d, [(x + math.cos(a) * r * k, y + math.sin(a) * r * k) for k in (-0.96, -0.5, 0, 0.5, 0.96)], r * 0.085, "Wood cream", 0.045)
        # a box of flowers under it
        a, _ = on.at(x, y - r * 1.42)
        for i in range(7):
            k = -1 + i / 3
            d.egg((a.x + k * r * 0.95, a.y + 0.02 * math.cos(i * 2.4), a.z + 0.07), (r * 0.24, r * 0.22, r * 0.24), P, around=10, along=6, paint=paint(lambda q, nn, i_, j, c=("#FF7FB0", "#FFD25E", "#FFFFFF")[i % 3]: mix(mix(c, "#7A2E6A", 0.25), c, ease(nn.y + 0.5))))
        for i in range(6):
            k = -0.85 + i * 0.34
            d.egg((a.x + k * r, a.y - r * 0.17, a.z + 0.045), (r * 0.26, r * 0.17, r * 0.22), P, around=10, along=6, paint=paint(lambda q, nn, i_, j: mix("#1F8F6A", "#8AD45E", ease(nn.y + 0.4))))
    d.egg((0.02, 0.17, 1.02), (0.44, 0.10, 0.22), P, around=20, along=8, paint=("wrock", 0.02, 0.26))
    return [trunk, frames, d.finish(1)]


GREEN = lambda h: paint(lambda q, nn, i, j: mix("#1C7A62", "#8AD45E", ease(q.y / max(0.1, h))))
LEAF = lambda: two("#1C7A62", "#9BDD62", "#D0F58A")
LAMPS = []


def lamp_flower(x, z, h, lean, size=1.0, front=False):
    """A bellflower with light in it on a bent stem."""
    p = Cage("Lamp flower")
    top, tip = V((lean, h, 0)), V((lean + 0.30 * math.copysign(1, lean), h - 0.16, 0.05))
    limb(p, [V((0, -0.1, 0)), V((lean * 0.25, h * 0.45, 0)), V((lean * 0.75, h * 0.92, 0)), top + V((lean * 0.25, 0.04, 0)), tip], [(0, 0.045), (0.7, 0.030), (1, 0.020)], P, GREEN(h), 10, 5)
    for k in range(3):
        s, y = (1 if k % 2 else -1), h * (0.10 + 0.17 * k)
        petal(p, [V((lean * 0.12 * k, y, 0)), V((s * 0.18, y + 0.20, 0.05)), V((s * 0.38, y + 0.24, 0.08)), V((s * 0.56, y + 0.10, 0.10))], V((0, 0.8, 0.6)), 0.095, SHARP, P, LEAF(), cup=0.35, thick=0.010, steps=4)
    c = tip - V((0, 0.02, 0))
    p.egg(tuple(c - V((0, 0.20, 0)) * size), (0.082 * size, 0.115 * size, 0.082 * size), "Lamp", around=16, along=10)
    for i in range(6):
        a = TAU * i / 6
        o = V((math.cos(a), 0, math.sin(a)))
        petal(p, [c + o * 0.015, c + (o * 0.105 - UP * 0.09) * size, c + (o * 0.135 - UP * 0.22) * size, c + (o * 0.225 - UP * 0.31) * size], o + UP * 0.2, 0.085 * size, [(0, 0.35), (0.4, 1), (0.75, 0.95), (1, 0.10)], "Bell", two("#7A4BE0", "#FFB0E0", None, "#FFD9EE"), cup=0.45, thick=0.007, steps=4)
    ob = put(p.finish(1), x, z, front=front)
    LAMPS.append((ob.matrix_world @ U(c - V((0, 0.36, 0)) * size), 1.0))
    return ob


PINK, GOLD, LILAC, SKY = ("#E2307E", "#FF8FB6", "#FFD3DE"), ("#F2742A", "#FFC45E", "#FFEBA8"), ("#7A3FE0", "#C79BFF", "#F0DCFF"), ("#2F62D8", "#7FB8FF", "#DDF0FF")


def giant_flower(x, z, h, r, cols, lean=0.0, turn=0.0, look_=(0, 0.35, 1), front=False):
    p = Cage("Giant flower")
    top = V((lean, h, 0.05))
    limb(p, [V((0, -0.1, 0)), V((lean * 0.1, h * 0.4, 0)), V((lean * 0.6, h * 0.8, 0)), top], [(0, 0.055), (1, 0.035)], P, GREEN(h), 10, 5)
    for s in (-1, 1):
        y = h * 0.16
        petal(p, [V((0, y, 0)), V((s * 0.20, y + 0.22, 0.05)), V((s * 0.44, y + 0.24, 0.10)), V((s * 0.66, y + 0.04, 0.14))], V((0, 0.8, 0.6)), 0.12, SHARP, P, LEAF(), cup=0.35, thick=0.012, steps=4)
    n = V(look_).normalized()
    e1 = n.cross(V((0.05, 1, 0.1))).normalized()
    e2 = n.cross(e1)
    for ring, (k, wide, up) in enumerate(((1.0, 0.36, 0.10), (0.68, 0.30, 0.26))):
        for i in range(7):
            a = TAU * (i + 0.5 * ring) / 7
            o = e1 * math.cos(a) + e2 * math.sin(a)
            petal(p, [top + o * r * 0.08, top + (o * 0.42 + n * up) * r * k, top + (o * 0.82 + n * up * 0.9) * r * k, top + (o * 1.05 - n * 0.02) * r * k], n, r * wide, ROUND, P, two(cols[0], cols[1], cols[2]), cup=0.40, thick=0.010, steps=4)
    p.egg(tuple(top + n * r * 0.12), (r * 0.22,) * 3, P, around=18, along=10, paint=paint(lambda q, nn, i, j: mix("#F08A1E", "#FFE77A", ease((nn.y + 0.5)))))
    return put(p.finish(1), x, z, 1.0, turn, front=front)


def mushroom(x, z, h, r, cap, side=1, glow=True, front=False):
    p = Cage("Big mushroom")
    vk.COLOURS.setdefault("Cap Spot", "#FFF6E0")
    plants.toadstool(p, (0, 0, 0), h, r, (0.06 * side, 0.0), cap)
    ob = put(p.finish(1), x, z, front=front)
    if glow:
        for s in ob.material_slots:
            if s.material.name == "Cap Spot":
                s.link = "OBJECT"
                s.material = vk.material("Glow spot")
    return ob


def castle():
    """Slim towers on a rock."""
    p = Cage("Castle")
    p.egg((0, -1.0, 0), (3.2, 1.9, 1.8), P, around=36, along=18, paint=paint(lambda q, nn, i, j: mix("#7FA8D0", "#8FD0A4", ease((nn.y - 0.2) / 0.5))))
    for x, h, r, roof in ((0, 3.9, 0.42, "#FF7DB0"), (-0.85, 2.7, 0.34, "#4FC0DC"), (0.90, 3.0, 0.34, "#4FC0DC"), (-1.65, 1.8, 0.30, "#FF7DB0"), (1.70, 1.9, 0.28, "#FF7DB0"), (-0.42, 1.8, 0.45, "#4FC0DC"), (0.48, 1.7, 0.45, "#4FC0DC")):
        n = 20
        ring = lambda y, k: [(x + math.cos(TAU * j / n) * r * k, y, math.sin(TAU * j / n) * r * k) for j in range(n)]
        p.rows([ring(y, k) for y, k in ((0.2, 1.05), (h * 0.5, 0.92), (h * 0.86, 0.90), (h * 0.90, 1.22), (h, 1.22), (h * 1.001, 1.10))], P, paint=paint(lambda q, nn, i, j, h=h: mix("#C3AEE6", "#FFF6F2", ease((q.y - 0.2) / (h - 0.2)) * 0.7 + 0.3 * ease(-nn.x))))
        p.rows([ring(h + y, k) for y, k in ((-0.02, 1.36), (0.10, 1.16), (0.45, 0.66), (0.90, 0.28), (1.35, 0.04))], P, paint=paint(lambda q, nn, i, j, roof=roof: mix(roof, "#FFFFFF", 0.30 * ease(-nn.x + 0.2))))
        p.egg((x, h + 1.40, 0), (0.07, 0.09, 0.07), "Wood gold", around=10, along=6)
        p.egg((x, h * 0.66, r * 0.90), (0.10, 0.18, 0.05), "Window", around=12, along=8)
    return p.finish(1)


def cliffs():
    """Round-shouldered rocks leaning on one another, cut by cracks that run down them, a cap of grass hanging over each."""
    p = Cage("Cliff")
    for x, high, zz, r, sd in ((-2.15, 6.3, 0.15, 1.45, 1), (1.75, 4.75, 0.1, 1.15, 2), (0.0, 4.95, -0.75, 1.75, 3), (-4.3, 4.6, 0.0, 1.5, 4), (2.95, 3.05, 0.45, 0.95, 5), (-6.2, 3.0, 0.2, 1.3, 6), (3.95, 1.75, 0.65, 0.80, 7), (-1.25, 2.5, 1.05, 0.62, 8), (1.25, 1.7, 1.15, 0.52, 9), (4.85, 1.05, 0.8, 0.6, 10)):
        x = -x                                      # (what is made looks at us: its right is our left)
        rd = random.Random(sd)
        n, foot = 44, -0.9
        lean = V((rd.uniform(-0.10, 0.10), 0, 0))
        crack = [0.10 * abs(math.sin(TAU * j / n * 2.5 + sd * 1.7)) ** 0.6 + 0.05 * abs(math.sin(TAU * j / n * 5.5 + sd)) for j in range(n)]
        rows, kind = [], []
        for t, g, what in ((0.0, 1.10, 0), (0.22, 1.02, 0), (0.45, 0.98, 0), (0.66, 0.96, 0), (0.80, 0.93, 0), (0.88, 0.90, 0), (0.885, 0.99, 1), (0.915, 1.00, 1), (0.95, 0.90, 1), (0.98, 0.66, 1), (0.995, 0.34, 1)):
            row = []
            for j in range(n):
                a = TAU * j / n
                k = g * (0.90 + crack[j] * (0.5 if what else 1.0) + 0.13 * noise(V((math.cos(a) * 1.2 + sd * 5, t * high * 0.55, math.sin(a) * 1.2))))
                drip = (0.16 * noise(V((j * 0.55, sd * 3.0, 1.0))) - 0.05) if t in (0.885, 0.915) else 0.0
                row.append((x + lean.x * t * high + math.cos(a) * r * k, foot + high * t + drip * (1.4 if t == 0.885 else 0.6), zz + math.sin(a) * r * k * 0.85))
            rows.append(row)
            kind.append(what)
        rows.append([(x + lean.x * high, foot + high, zz)])
        kind.append(1)

        def rock(q, nn, i, j, kind=kind, sd=sd, crack=crack, high=high):
            if kind[i]:
                return mix("#1F8F6A", "#B4E86A", ease(0.30 + 0.60 * nn.y + 0.35 * noise(q * 1.3)))
            t = 0.20 + 2.6 * crack[j % len(crack)] + 0.26 * noise(V((q.x * 0.8, q.y * 1.5, q.z * 0.8 + sd))) + 0.24 * (q.y + 0.9) / high
            return vk.ramp([(0.0, "#4E4A92"), (0.40, "#8377BC"), (0.75, "#BBA4D6"), (1.0, "#F0D2E0")], t)
        p.rows(rows, P, paint=paint(rock), cap0=False, cap1=False)
    return p.finish(1)


def fall():
    """The water: three sheets, one before the other, each with an edge of its own and streaks running down; foam where it lands."""
    p = Cage("Fall")
    for k, (x, w0, w1, y0, out) in enumerate(((0.0, 0.70, 0.98, 3.90, 0.0), (-0.36, 0.26, 0.40, 3.93, 0.10), (0.34, 0.22, 0.36, 3.93, 0.12))):
        n, m = 44, 34
        rows = []
        for i in range(m + 1):
            t = i / m
            y = y0 + 0.10 * math.sin(min(1, t / 0.08) * math.pi) - (y0 + 0.75) * max(0.0, (t - 0.05) / 0.95) ** 1.25
            row = []
            for j in range(n + 1):
                u = -1 + 2 * j / n
                w = (w0 + (w1 - w0) * t) * (1 + 0.10 * noise(V((k * 7.0, t * 5.0, 3.0 if u < 0 else 9.0))) * abs(u))
                bulge = 0.16 * math.sqrt(max(0.0, 1 - u * u)) + 0.035 * noise(V((u * 5 * w, t * 1.4, k * 3.0)))
                row.append((x + u * w, y, 0.55 + out + 0.55 * ease(t / 0.10) + 0.35 * t + bulge))
            rows.append(row)

        def water(q, nn, i, j, k=k):
            u, t = -1 + 2 * j / 44, i / 34
            s = 0.5 + 0.5 * noise(V((q.x * 9.0 + k * 5, t * 2.2 - 0.3 * u * u, k * 2.0))) + 0.30 * noise(V((q.x * 21.0, t * 4.0, 5.0 + k)))
            c = mix("#3FAEE0", "#C9F2FF", ease((s - 0.25) / 0.6))
            return mix(c, "#FFFFFF", max(ease((abs(u) - 0.72) / 0.28) * 0.8, ease((t - 0.72) / 0.28) * 0.75, 0.7 * ease((s - 0.80) / 0.2)))
        p.rows(rows, "Water", around=False, cap0=False, cap1=False, paint=vk.over("Water", water), out=lambda c: Vector((0, -1, 0)))
    r = random.Random(5)
    for i in range(26):
        u = -1 + 2 * i / 25
        s = r.uniform(0.13, 0.27) * (1.15 - 0.4 * abs(u))
        p.egg((u * 1.25, -0.68 + r.uniform(-0.04, 0.12) * (1 - abs(u)), 1.62 + r.uniform(-0.1, 0.35)), (s * 1.2, s, s), "Foam", around=12, along=8)
    return p.finish(1)


def pool():
    x, z, a, b = POOL
    p = Cage("Pool")
    p.rows([[(x_ := 0.0, 0.0, 0.0)]] + [[(math.cos(TAU * j / 60) * a * r, 0, math.sin(TAU * j / 60) * b * r) for j in range(60)] for r in (0.35, 0.7, 0.9, 1.12)], "Pool", cap0=False, cap1=False, out=lambda c: Vector((0, 0, 1)),
           paint=vk.over("Pool", lambda q, nn, i, j: mix("#2F9FD6", "#9BE6F2", max(ease((i - 2) / 2), 0.8 * ease((-q.z / b + 0.1) / 0.8)))))
    put(p.finish(1), x, z, y=0.20)
    p = Cage("Pool stones")
    r = random.Random(3)
    for i in range(26):
        t = TAU * i / 26 + r.uniform(-0.07, 0.07)
        s = r.uniform(0.12, 0.24)
        if math.sin(t) > 0.55:                                  # (behind: the cliff)
            continue
        q = (x + math.cos(t) * a * 1.08, z + math.sin(t) * b * 1.08)
        p.egg((-q[0], 0.24 + s * 0.2, -q[1]), (s * 1.4, s * 0.85, s), P, around=16, along=10, paint=("wrock", 0.12, 0.24 + s))
    p.finish(1)


def fairy_ring(x, z, seed):
    """A string of small lights in the air between two trees is Vishu!'s; here small mushrooms stand in a ring."""
    r = random.Random(seed)
    for i in range(5):
        a = TAU * i / 5 + 0.4
        s = r.uniform(0.10, 0.17)
        mushroom(x + math.cos(a) * 0.30, z + math.sin(a) * 0.22, s * 1.3, s * 0.72, (("#0FA0A8", "#7FF0D0"), ("#D9408E", "#FFA6C2"))[i % 2], 1 if i % 2 else -1)


def blossoms(x, z, wide, deep, many, seed, size=1.0, front=False):
    """Little five-petalled flowers and blades standing together in the lawn, clean and few."""
    r = random.Random(seed)
    p = Cage("Blossoms")
    for i in range(many):
        a, k = r.uniform(0, TAU), math.sqrt(r.uniform(0, 1))
        X, Z = math.cos(a) * wide * k, math.sin(a) * deep * k
        h = r.uniform(0.12, 0.26) * size
        lean = r.uniform(-0.05, 0.05)
        top = V((X + lean, h, Z))
        p.tube([(X, -0.05, Z), (X + lean * 0.3, h * 0.5, Z), tuple(top)], [0.011 * size, 0.009 * size, 0.008 * size], P, around=6, paint=GREEN(0.3))
        c = (("#FF8FC0", "#FFD9E8"), ("#FFC23E", "#FFF0A8"), ("#FFFFFF", "#FFF6E8"), ("#A884FF", "#E2D2FF"), ("#6FB4FF", "#D6ECFF"))[r.randrange(5)]
        n = V((r.uniform(-0.3, 0.3), 0.75, 0.75)).normalized()
        e1 = n.cross(V((1, 0.1, 0))).normalized()
        e2 = n.cross(e1)
        s = r.uniform(0.040, 0.058) * size
        for j in range(5):
            t = TAU * j / 5
            o = e1 * math.cos(t) + e2 * math.sin(t)
            p.egg(tuple(top + o * s * 0.80), (s * 0.55, s * 0.24, s * 0.62), P, turn=Matrix((o.cross(n), n, o)).transposed(), around=8, along=5, paint=paint(lambda q, nn, i_, j_, c=c, top=top, s=s: mix(c[0], c[1], ease((q - top).length / (s * 1.4)))))
        p.egg(tuple(top + n * s * 0.12), (s * 0.36,) * 3, P, around=8, along=5, paint=paint(lambda q, nn, i_, j_: "#FFD23E" and vk.rgb("#FFC93A")))
        for _ in range(2):
            b, g = r.uniform(0, TAU), r.uniform(0.09, 0.19) * size
            d = V((math.cos(b), 0, math.sin(b)))
            petal(p, [V((X, -0.02, Z)), V((X, g * 0.6, Z)) + d * g * 0.15, V((X, g, Z)) + d * g * 0.45], d + UP * 0.3, 0.013 * size, SHARP, P, LEAF(), cup=0.3, thick=0.004, steps=2)
    return put(p.finish(1), x, z, front=front)


def bush(x, z, s, stops, seed, front=False):
    r = random.Random(seed)
    balls = [((0, 0.42, 0), (0.70, 0.56, 0.62)), ((0.58, 0.28, 0.10), (0.48, 0.38, 0.44)), ((-0.56, 0.30, 0.10), (0.50, 0.40, 0.44)), ((r.uniform(-0.2, 0.3), 0.34, 0.42), (0.44, 0.36, 0.36))]
    return put(crowned("Bush", balls, -0.1, 1.05, stops, seed), x, z, s, r.uniform(-20, 20), front=front)


def build(h):
    lawn()
    r = random.Random(8)
    c = h["cloud"]
    vk.RAMPS["wcloud"] = [(0.0, c[0]), (0.45, c[1]), (1.0, c[2])]
    # far: hills, the fall, the castle, clouds
    p = Cage("Hills")
    for x, y, z, rx, ry, rz, s in ((-11, -1.0, 21, 9.0, 4.2, 5, 1), (12.5, -1.2, 21, 9.0, 4.3, 5, 2), (0.5, -2.0, 27, 16, 3.7, 4, 3)):
        p.egg((-x, y, -z), (rx, ry, rz), P, around=64, along=30, paint=paint(lambda q, n, i, j, s=s: vk.ramp("wfar", 0.25 + q.y / 4 + 0.22 * noise(q * 0.45 + V((s, 0, 0))))))
    p.finish(1)
    put(castle(), 5.15, 26, 1.02, 0, y=2.0)
    for o in (cliffs(), fall()):
        put(o, -3.35, 14.6, 0.92, 6, y=1.05)
    pool()
    for x, y, z, s in ((-9.4, 6.3, 30, 1.5), (-1.2, 7.6, 33, 1.2), (9.9, 7.0, 31, 1.45), (4.2, 8.4, 34, 1.0)):
        o = crowned("Cloud", [((0, 0, 0), (1.0, 0.56, 0.6)), ((0.92, -0.12, 0), (0.66, 0.40, 0.5)), ((-0.95, -0.14, 0), (0.62, 0.38, 0.5)), ((0.36, 0.30, 0), (0.62, 0.50, 0.5)), ((-0.42, 0.22, 0), (0.52, 0.42, 0.5)), ((1.55, -0.22, 0), (0.42, 0.26, 0.4))], -0.6, 0.8, "wcloud", int(x * 7))
        put(o, x, z, s, y=y)
    # the wood on both sides: pink and violet in blossom here and there
    for x, z, s, sd, st in ((-7.9, 13.5, 1.45, 3, "wleaf"), (-6.6, 15.5, 1.25, 4, "wpink"), (-9.6, 12.0, 1.7, 5, "wleaf"), (7.6, 14.5, 1.30, 6, "wleaf"), (9.0, 13.0, 1.55, 7, "wviolet"), (10.8, 12.0, 1.7, 8, "wleaf"),
                            (-6.6, 9.0, 1.40, 9, "wviolet"), (5.35, 9.6, 1.15, 10, "wpink"), (7.3, 8.6, 1.45, 11, "wleaf"), (-5.5, 11.4, 1.00, 12, "wpink"), (-9.0, 7.0, 1.7, 15, "wleaf"), (9.6, 6.6, 1.7, 16, "wviolet")):
        tree(x, z, s, sd, st)
    for o in home():
        put(o, -3.75, 4.4, 0.98, 14)
    put(crowned("Home crown", [((0, 0, 0), (1.7, 0.75, 1.3)), ((-1.5, 0.1, 0.2), (1.3, 0.7, 1.1)), ((1.5, 0.15, 0.1), (1.35, 0.72, 1.1)), ((0.6, -0.30, 0.7), (0.9, 0.45, 0.7)), ((-0.8, -0.25, 0.7), (0.9, 0.45, 0.7)), ((-2.3, 0.05, 0.4), (0.85, 0.50, 0.8)), ((2.5, 0.05, 0.3), (0.85, 0.50, 0.8))], -0.9, 0.9, "wleaf", 40), -3.75, 4.6, 1.0, 180, y=4.12)
    tree(5.05, 5.2, 1.42, 21, "wleaf", 1.15)
    # lamps and flowers as tall as a child
    lamp_flower(-2.35, 2.9, 1.42, 0.22)
    lamp_flower(3.45, 3.3, 1.75, -0.30, 1.15)
    lamp_flower(3.05, 2.7, 1.05, 0.18, 0.9)
    lamp_flower(-5.1, 3.4, 1.9, 0.26, 1.1)
    for a in ((-3.30, 1.75, 0.80, 0.34, PINK, 0.05), (-2.88, 2.25, 0.55, 0.26, GOLD, -0.05), (3.70, 1.95, 0.98, 0.36, GOLD, -0.10), (3.12, 1.70, 0.55, 0.26, LILAC, 0.04), (-4.55, 1.9, 1.05, 0.36, SKY, 0.08), (4.75, 2.0, 0.80, 0.33, PINK, -0.05)):
        giant_flower(*a)
    mushroom(2.55, 3.9, 0.92, 0.50, ("#0FA0A8", "#7FF0D0"), 1)
    mushroom(2.05, 4.3, 0.55, 0.32, ("#D9408E", "#FFA6C2"), -1)
    mushroom(-1.80, 4.1, 0.50, 0.30, ("#0FA0A8", "#7FF0D0"), 1)
    mushroom(-1.45, 4.5, 0.30, 0.20, ("#7A3FE0", "#C79BFF"), -1)
    fairy_ring(1.55, 2.35, 4)
    for x, z, k, s in ((-4.2, 2.6, "GiantLeaf", 0.62), (4.45, 2.6, "GiantLeaf", 0.66), (-2.75, 3.3, "Fern", 0.70), (2.75, 3.1, "Fern", 0.66), (4.3, 3.6, "Fern", 0.9), (-1.95, 3.3, "Fern", 0.46)):
        put({"GiantLeaf": plants.giant_leaf, "Fern": plants.fern}[k](), x, z, s, r.uniform(0, 360))
    for x, z, s, sd, st in ((-5.0, 3.2, 0.8, 22, "wleaf"), (5.5, 3.0, 0.9, 24, "wpink"), (1.55, 6.8, 0.75, 25, "wleaf"), (-0.9, 7.2, 0.66, 26, "wviolet"), (0.35, 8.2, 0.85, 27, "wleaf"), (3.4, 6.6, 0.8, 28, "wpink"), (-5.9, 1.9, 0.9, 29, "wviolet"), (6.0, 1.9, 0.9, 30, "wleaf")):
        bush(x, z, s, st, sd)
    # by the path
    for i, (x, z, w, d, n) in enumerate(((-1.35, 1.05, 0.36, 0.20, 9), (1.45, 1.10, 0.36, 0.18, 9), (-2.35, 1.35, 0.34, 0.20, 9), (2.45, 1.20, 0.34, 0.18, 9), (0.40, 2.0, 0.30, 0.18, 7), (-0.75, 2.9, 0.30, 0.2, 7), (-1.85, -1.15, 0.36, 0.16, 8), (1.95, -1.20, 0.36, 0.16, 8), (-0.50, -1.65, 0.26, 0.12, 5), (3.3, -1.0, 0.4, 0.2, 9), (-3.4, -1.0, 0.4, 0.2, 9), (-3.9, 1.1, 0.4, 0.2, 9), (4.1, 1.1, 0.4, 0.2, 9))):
        blossoms(x, z, w, d, n, 50 + i, 1.0 if z > 0 else 0.9)
    for x, z, s in ((0.95, 3.1, 0.55), (-0.15, 1.3, 0.38), (0.62, -1.30, 0.42), (-1.05, -1.75, 0.40), (1.15, -1.95, 0.42), (2.75, -1.75, 0.45), (-2.65, -1.65, 0.45), (0.85, 5.2, 0.6), (-0.4, 5.0, 0.55), (1.9, 5.6, 0.6), (-2.2, 6.0, 0.6)):
        put(plants.SCENERY["Tuft"](), x, z, s, r.uniform(0, 360))
    p = Cage("Stones")
    for x, z, s in ((1.80, 0.72, 0.15), (2.05, 0.80, 0.09), (-1.80, 0.66, 0.12), (-0.95, -0.92, 0.10), (3.2, 0.7, 0.13), (-3.0, 0.72, 0.16), (0.75, 0.66, 0.07), (-0.55, 0.62, 0.06), (2.6, -0.85, 0.11), (-2.5, -0.80, 0.09)):
        g = float(rise(np.float64(x), np.float64(z)))
        p.egg((-x, g + s * 0.35, -z), (s * 1.25, s * 0.78, s), P, around=20, along=12, paint=("wrock", g - s * 0.4, g + s * 1.1))
    p.finish(1)
    # the front: leaves and flowers in the corners, close to us
    for x, z, s, a in ((-2.72, -2.6, 0.55, 30), (2.80, -2.6, 0.58, 200)):
        o = put(plants.giant_leaf(), x, z, s, a, front=True)
        o.modifiers.new("Smooth", "SUBSURF").render_levels = 2
    giant_flower(-2.22, -2.75, 0.34, 0.20, GOLD, 0.05, front=True)
    giant_flower(2.26, -2.70, 0.38, 0.21, PINK, -0.05, front=True)
    mushroom(-1.86, -2.85, 0.20, 0.13, ("#0FA0A8", "#7FF0D0"), 1, front=True)
    mushroom(1.88, -2.80, 0.17, 0.11, ("#7A3FE0", "#C79BFF"), -1, front=True)
    bush(-2.86, -2.85, 0.42, "wleaf", 61, True)
    bush(2.92, -2.85, 0.44, "wleaf", 62, True)


# ------------------------------------------------------------------------------------------------ the hour

def dress(name):
    h = HOURS[name]
    s = bpy.context.scene
    lamps = h["lamps"]
    for stuff, colour, e in (("Lamp", "#FFD07A", 1.5 * lamps), ("Window", "#FFC25A", 0.95 * lamps), ("Glow spot", "#A8FFE6", 0.55 * lamps), ("Water", "#BFEFFF", 0.05 if name != "night" else 0.16), ("Foam", "#E8FAFF", 0.12)):
        m = bpy.data.materials.get(stuff)
        if m:
            n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
            n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = (*[vk.lin(v) for v in vk.rgb(colour)], 1), min(e, 6.0)
    # the lamps' bells: light comes through them, in their own colours
    t = bpy.data.materials["Bell"].node_tree
    n = next(q for q in t.nodes if q.type == "BSDF_PRINCIPLED")
    t.links.new(n.inputs["Base Color"].links[0].from_socket, n.inputs["Emission Color"])
    n.inputs["Emission Strength"].default_value = {"dusk": 0.35, "night": 1.15, "dawn": 0.10}[name]
    air, thick = h["air"]
    for m in bpy.data.materials:
        if not m.node_tree or not any(q.type == "BSDF_PRINCIPLED" for q in m.node_tree.nodes):
            continue
        t = m.node_tree
        n = next(q for q in t.nodes if q.type == "BSDF_PRINCIPLED")
        n.inputs["Roughness"].default_value, n.inputs["Specular IOR Level"].default_value = (0.12, 0.6) if m.name == "Pool" else (0.35, 0.4) if m.name.startswith("Wood g") else (0.62, 0.22)
        # the air between us and it: the farther, the more of its colour (only as we see it: it gives no light)
        o = next(q for q in t.nodes if q.type == "OUTPUT_MATERIAL")
        cam, way, mul, e, x = [t.nodes.new(k) for k in ("ShaderNodeCameraData", "ShaderNodeMapRange", "ShaderNodeMath", "ShaderNodeEmission", "ShaderNodeMixShader")]
        way.interpolation_type = "SMOOTHSTEP"
        way.inputs["From Min"].default_value, way.inputs["From Max"].default_value, way.inputs["To Max"].default_value = 11.5, 36.0, thick
        ray = t.nodes.new("ShaderNodeLightPath")
        mul.operation = "MULTIPLY"
        e.inputs[0].default_value = (*[vk.lin(v) for v in vk.rgb(air)], 1)
        t.links.new(cam.outputs["View Z Depth"], way.inputs["Value"])
        t.links.new(way.outputs[0], mul.inputs[0]); t.links.new(ray.outputs["Is Camera Ray"], mul.inputs[1])
        t.links.new(mul.outputs[0], x.inputs[0]); t.links.new(n.outputs[0], x.inputs[1]); t.links.new(e.outputs[0], x.inputs[2]); t.links.new(x.outputs[0], o.inputs[0])
    w = bpy.data.worlds.new("Sky")
    s.world = w
    w.use_nodes = True
    t = w.node_tree
    bg = t.nodes["Background"]
    co, sep, ra = t.nodes.new("ShaderNodeTexCoord"), t.nodes.new("ShaderNodeSeparateXYZ"), t.nodes.new("ShaderNodeValToRGB")
    t.links.new(co.outputs["Generated"], sep.inputs[0]); t.links.new(sep.outputs["Z"], ra.inputs[0]); t.links.new(ra.outputs[0], bg.inputs[0])
    el = ra.color_ramp.elements
    while len(el) > 1:
        el.remove(el[-1])
    for i, (at, c) in enumerate(h["sky"]):
        k = el[0] if i == 0 else el.new(at)
        k.position, k.color = at, (*[vk.lin(v) for v in vk.rgb(c)], 1)
    bg.inputs[1].default_value = h["world"]
    a, up = math.radians(h["sun"][0]), math.radians(h["sun"][1])
    d = Vector((math.sin(a) * math.cos(up), -math.cos(a) * math.cos(up), math.sin(up)))        # (from behind the viewer, to one side)
    q = bpy.data.lights.new("Sun", "SUN")
    q.energy, q.color, q.angle = h["power"], h["sun_colour"], math.radians(h["soft"])
    o = bpy.data.objects.new("Sun", q)
    o.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    s.collection.objects.link(o)
    (c, e) = h["fill"]
    look.light("Soft", (1.5, -10, 6.5), 7, e, c, (0, 1, 0.8))
    if lamps > 1:
        for i, (at, k) in enumerate(LAMPS + [(Vector((-3.55, 2.9, 0.95)), 1.4)]):
            q = bpy.data.lights.new("Lamplight", "POINT")
            q.energy, q.color, q.shadow_soft_size = 4.0 * lamps ** 1.5 * k, (1.0, 0.68, 0.36), 0.16
            o = bpy.data.objects.new("Lamplight", q)
            o.location = at
            s.collection.objects.link(o)
    if h["stars"]:
        r = random.Random(12)
        p = Cage("Stars")
        vk.COLOURS["Star light"] = "#FFFFFF"
        for i in range(240):
            x, y = r.uniform(-20, 20), 1.0 + 17 * r.uniform(0, 1)
            k = 0.030 + 0.075 * r.uniform(0, 1) ** 3
            p.egg((-x, y, -58), (k, k, k), "Star light", around=8, along=5)
        o = p.finish(0)
        moon = Cage("Moon")
        moon.egg((0.0, 5.9, -56), (4.7, 4.7, 0.3), "Moon", around=80, along=40)
        for x, y, k in ((1.6, 1.4, 0.75), (-1.7, 0.6, 1.0), (0.4, -1.5, 0.62), (-0.6, 2.4, 0.5), (2.3, -0.7, 0.42)):
            vk.COLOURS["Moon shade"] = "#F0DDB4"
            moon.egg((x, 5.9 + y, -55.72), (k, k, 0.05), "Moon shade", around=32, along=12)
        for ob in (o, moon.finish(0)):
            ob.visible_diffuse = ob.visible_glossy = ob.visible_shadow = False
        for m, c, e in (("Star light", "#FFF6DC", 1.0), ("Moon", "#FFF6DA", 0.96), ("Moon shade", "#F3E3BE", 0.94)):
            t = bpy.data.materials[m].node_tree
            em = t.nodes.new("ShaderNodeEmission")
            em.inputs[0].default_value, em.inputs[1].default_value = (*[vk.lin(v) for v in vk.rgb(c)], 1), e
            t.links.new(em.outputs[0], next(q for q in t.nodes if q.type == "OUTPUT_MATERIAL").inputs[0])


def camera():
    s = bpy.context.scene
    c = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    s.collection.objects.link(c)
    s.camera = c
    c.location = (0, -DISTANCE, EYE)
    c.rotation_euler = (math.radians(90 - PITCH), 0, 0)
    c.data.sensor_fit, c.data.sensor_width = "HORIZONTAL", 36
    c.data.lens = 18 / (math.tan(math.radians(FOV / 2)) * W / H)
    c.data.clip_end = 200
    c.data.dof.use_dof, c.data.dof.focus_distance, c.data.dof.aperture_fstop = True, DISTANCE + 1.0, 3.2        # (the near corners and the far country a little soft)
    s.render.resolution_x, s.render.resolution_y = W, H


def balls():
    """The hour's light in two small pictures of a ball where the players' things stand (white: how lit, black: what shines on it)."""
    out = []
    for name, c, rough, spec in (("Ball white", "#A0A0A0", 1.0, 0.0), ("Ball black", "#000000", 0.24, 0.6)):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
        n.inputs["Base Color"].default_value, n.inputs["Roughness"].default_value, n.inputs["Specular IOR Level"].default_value = (*[vk.lin(v) for v in vk.rgb(c)], 1), rough, spec
        bpy.ops.mesh.primitive_uv_sphere_add(segments=96, ring_count=64, radius=0.42, location=(0, 0.1, 1.0))
        o = bpy.context.object
        o.name = name
        o.data.materials.append(m)
        for q in o.data.polygons:
            q.use_smooth = True
        o.visible_shadow = o.visible_diffuse = o.visible_glossy = False
        out.append(o)
    k = bpy.data.objects.new("Ball camera", bpy.data.cameras.new("Ball camera"))
    bpy.context.scene.collection.objects.link(k)
    k.data.type, k.data.ortho_scale = "ORTHO", 0.84
    k.rotation_euler = (math.radians(90 - PITCH), 0, 0)
    k.location = Vector((0, 0.1, 1.0)) + k.rotation_euler.to_matrix() @ Vector((0, 0, 1.2))
    return out, k


if __name__ == "__main__":
    import time
    ap = argparse.ArgumentParser()
    ap.add_argument("--hour", default="dawn")
    ap.add_argument("--layer", default="back,front,ball")
    ap.add_argument("--samples", type=int, default=128)
    ap.add_argument("--part", type=float, default=1.0)
    ap.add_argument("--out", default=OUT)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    t0 = time.time()
    s = bpy.context.scene
    look.clear()
    build(HOURS[a.hour])
    dress(a.hour)
    camera()
    look.gpu(a.samples)
    s.view_settings.view_transform = "Standard"
    s.cycles.max_bounces, s.cycles.sample_clamp_indirect = 5, 4.0
    for o in FRONT:
        o.visible_shadow = o.visible_diffuse = False
    print("GARDEN", a.hour, "built", round(time.time() - t0, 1), "s")
    for layer in a.layer.split(","):
        s.render.resolution_percentage = int(100 * a.part)
        if layer == "ball":
            two_, k = balls()
            s.camera = k
            s.render.resolution_x = s.render.resolution_y = 256
            s.render.resolution_percentage = 100
            s.render.film_transparent, s.render.image_settings.color_mode = True, "RGBA"
            for o in s.objects:
                if o.type == "MESH":
                    o.visible_camera = o in two_
            for o in two_:
                two_[0].hide_render, two_[1].hide_render = o != two_[0], o != two_[1]
                look.shoot(os.path.abspath(os.path.join(a.out, f"garden_{a.hour}_{o.name.lower().replace(' ', '_')}.png")))
        else:
            s.render.film_transparent = layer == "front"
            s.render.image_settings.color_mode = "RGBA" if layer == "front" else "RGB"
            for o in s.objects:
                if o.type == "MESH":
                    o.visible_camera = (o in FRONT) == (layer == "front")
            look.shoot(os.path.abspath(os.path.join(a.out, f"garden_{a.hour}{'' if layer == 'back' else '_' + layer}.png")))
        print("GARDEN", a.hour, layer, round(time.time() - t0, 1), "s")
