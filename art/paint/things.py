"""What one paints with, modelled and rendered: the eight tools, the brush that follows a hand, a pot of colour. Two pictures of each: as it is
(the paint on it grey) and only its paint in white, which the game lays over it in the chosen colour.
    ./run.sh --things [name ...]     -> art/paint/things/<name>.png, <name>_paint.png    (tools/paint/hud.py puts them on the sheet)
Each stands in a frame 1 x 1 round (0, 0), the viewer at -y."""
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "dress")]
import kit  # noqa: E402
import room as boutique  # noqa: E402  (art/dress)
from kit import Piece, clamp, ease, lerp, material  # noqa: E402

OUT = os.path.join(HERE, "things")
TAU = math.tau
BLUE, GOLD, HAIR, CREAM, INK, CORAL = "#3F8FE8", "#F0B63C", "#FBEFD2", "#FBF5EA", "#4B3A49", "#F0654F"


def lacquer(c=BLUE):
    return material("Lacquer " + c, c, rough=0.28, spec=0.5, coat=0.5)


def paint():
    return material("(paint)", "#BDBDBD", rough=0.25, spec=0.45, coat=0.35)


def gold():
    return material("Gold", GOLD, rough=0.28, metal=0.6, coat=0.25)


def bristles():
    return material("Bristles", HAIR, rough=0.7, spec=0.2)


RAINBOW = ("#F0544F", "#F79A34", "#F9CE46", "#62BE5B", "#3FA7E6", "#8A66D9")


def brush(b, a, z, long=1.0, fat=1.0, dip=0.52, rainbow=False, tip=0.27):
    """A round brush from its tip at `a` along `z`: the character's own colours."""
    a, z = Vector(a), Vector(z).normalized()
    p = lambda t: a + z * t
    L = [(0.0, 0.004), (0.035, 0.022), (0.085, 0.050), (0.145, 0.070), (0.205, 0.074), (tip, 0.058)]
    if rainbow:
        for i, c in enumerate(RAINBOW):
            t0, t1 = tip * i / 6, tip * (i + 1) / 6
            r = lambda t: kit.curve(L, t) * fat
            b.tube([p(lerp(t0, t1 + (0.004 if i < 5 else 0), k / 5)) for k in range(6)], [r(lerp(t0, t1, k / 5)) for k in range(6)], material("Rainbow " + c, c, rough=0.35, coat=0.3), 28, caps=True)
    else:
        d = tip * dip
        b.tube([p(d + (tip - d) * k / 8) for k in range(9)], [kit.curve(L, d + (tip - d) * k / 8) * fat * (1.0 if k else 0.99) for k in range(9)], bristles(), 32)
        b.tube([p(d * 1.10 * k / 10) for k in range(11)], [kit.curve(L, d * 1.10 * k / 10) * fat * 1.045 for k in range(11)], paint(), 32)
    t = tip
    b.tube([p(t - 0.006), p(t), p(t + 0.012), p(t + 0.024), p(t + 0.03), p(t + 0.085), p(t + 0.092), p(t + 0.104), p(t + 0.115), p(t + 0.118)],
           [q * fat for q in (0.056, 0.063, 0.066, 0.063, 0.058, 0.053, 0.058, 0.059, 0.055, 0.045)], gold(), 32)
    t += 0.112
    H = [(0.0, 0.047), (0.06, 0.060), (0.13, 0.066), (0.24, 0.058), (0.36, 0.044), (0.46, 0.034), (0.50, 0.026), (0.515, 0.008)]
    b.tube([p(t + 0.515 * long * k / 24) for k in range(25)], [kit.curve(H, 0.515 * k / 24) * fat for k in range(25)], lacquer(), 32)


def thing_brush(b):
    brush(b, (-0.31, 0, -0.31), (1, 0, 1), fat=1.25, tip=0.30)


def thing_rainbow(b):
    brush(b, (-0.31, 0, -0.31), (1, 0, 1), fat=1.25, tip=0.30, rainbow=True)


def thing_cursor(b):
    brush(b, (-0.445, 0, -0.445), (1, 0, 1), fat=1.12, tip=0.32, long=1.45, dip=0.50)


def thing_spray(b):
    m = Matrix.Rotation(0.14, 3, "Y")
    at = lambda x, z, y=0: m @ Vector((x, y, z))
    body = [(-0.36, 0.150), (-0.35, 0.166), (-0.33, 0.170), (0.10, 0.170), (0.125, 0.163), (0.17, 0.115), (0.185, 0.085)]
    b.tube([at(0, z) for z, _ in body[:3]], [r for _, r in body[:3]], material("Steel", "#D8DBE0", rough=0.25, metal=0.8), 40)
    b.tube([at(0, z) for z in (-0.335, -0.33, 0.10, 0.105)], [0.166, 0.171, 0.171, 0.166], material("Can", CREAM, rough=0.35, coat=0.4), 40)
    b.tube([at(0, z) for z in (-0.235, -0.23, -0.02, -0.015)], [0.171, 0.1735, 0.1735, 0.171], paint(), 40)
    b.tube([at(0, z) for z, _ in body[3:]], [r * 0.985 for _, r in body[3:]], material("Steel", "#D8DBE0", rough=0.25, metal=0.8), 40)
    b.tube([at(0, z) for z in (0.18, 0.185, 0.27, 0.285)], [0.070, 0.076, 0.072, 0.058], paint(), 32)
    b.tube([at(-0.07, 0.235), at(-0.090, 0.235)], 0.020, material("Hole", INK, rough=0.6), 16)
    for x, z, r in ((-0.21, 0.255, 0.024), (-0.29, 0.305, 0.030), (-0.285, 0.215, 0.022), (-0.375, 0.250, 0.027), (-0.365, 0.345, 0.020), (-0.36, 0.165, 0.018)):
        b.ball(at(x, z), r, paint(), 18, 12)


def thing_neon(b):
    z = Vector((1, 0, 1)).normalized()
    a = Vector((-0.315, 0, -0.315))
    p = lambda t: a + z * t
    glow = material("(paint) glow", "#FFFFFF", rough=0.3)
    n = glow.node_tree.nodes["Principled BSDF"]
    n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = (1, 1, 1, 1), 0.55
    b.tube([p(t) for t in (0.0, 0.012, 0.05, 0.11)], [0.030, 0.044, 0.050, 0.052], glow, 28)
    b.tube([p(t) for t in (0.10, 0.105, 0.17, 0.215, 0.22)], [0.058, 0.066, 0.086, 0.100, 0.096], material("Neon grip", "#5A4A63", rough=0.4, coat=0.3), 32)
    b.tube([p(t) for t in (0.215, 0.22, 0.62, 0.63)], [0.098, 0.104, 0.104, 0.098], material("Neon body", "#43364D", rough=0.32, coat=0.5), 32)
    b.tube([p(t) for t in (0.30, 0.302, 0.352, 0.354)], [0.104, 0.1075, 0.1075, 0.104], glow, 32)
    b.tube([p(t) for t in (0.625, 0.63, 0.85, 0.872, 0.88)], [0.098, 0.108, 0.106, 0.092, 0.06], glow, 32)


def thing_glitter(b):
    glass = material("Glass", "#EAF3F8", rough=0.08, spec=0.6, coat=0.6, alpha=0.26)
    fill = material("(paint) glitter", "#D6D6D6", rough=0.45, bump=("glitter", 0.024, 0.30), spec=0.6)
    boutique.turned(b, [(0.19, 0.075), (0.198, 0.07), (0.205, 0.04), (0.205, -0.30), (0.190, -0.335), (0.0, -0.335)], fill, (0, 0, 0), 48)
    boutique.turned(b, [(0.155, 0.20), (0.175, 0.17), (0.218, 0.13), (0.226, 0.08), (0.226, -0.31), (0.205, -0.352), (0.0, -0.355)], glass, (0, 0, 0), 48)
    boutique.turned(b, [(0, 0.325), (0.165, 0.325), (0.182, 0.315), (0.186, 0.30), (0.186, 0.205), (0.178, 0.195), (0, 0.195)], gold(), (0, 0, 0), 48)
    st = [(math.sin(i * math.pi / 5) * (0.108 if i % 2 == 0 else 0.055), math.cos(i * math.pi / 5) * (0.108 if i % 2 == 0 else 0.055)) for i in range(10)]
    b.plate(st, material("Star", "#FFF7DE", rough=0.4, coat=0.3), 0.03, (0, -0.225, -0.13), puff=0.02)
    for x, z, r in ((0.31, 0.25, 0.034), (0.39, 0.07, 0.022), (-0.32, 0.17, 0.026)):
        b.plate([(math.sin(i * math.pi / 4) * (r * 1.7 if i % 2 == 0 else r * 0.55), math.cos(i * math.pi / 4) * (r * 1.7 if i % 2 == 0 else r * 0.55)) for i in range(8)], paint(), 0.012, (x, -0.1, z), puff=0.006)


def thing_stamp(b):
    wood = lacquer(CORAL)
    boutique.turned(b, [(0, 0.34), (0.05, 0.337), (0.098, 0.31), (0.120, 0.262), (0.112, 0.205), (0.078, 0.150), (0.058, 0.09), (0.062, 0.02), (0.10, -0.04), (0.12, -0.055), (0, -0.055)], wood, (0, 0, 0), 48)
    boutique.box(b, -0.235, 0.235, -0.12, 0.12, -0.175, -0.045, material("Stamp wood", "#E2B684", rough=0.45, coat=0.2), 0.03)
    boutique.box(b, -0.215, 0.215, -0.11, 0.11, -0.232, -0.170, material("Rubber", "#5A4A63", rough=0.6), 0.016)
    boutique.box(b, -0.222, 0.222, -0.115, 0.115, -0.262, -0.226, paint(), 0.014)


def thing_eraser(b):
    m = Matrix.Rotation(-0.42, 3, "Y")

    def slab(x0, x1, h, d, r, mat):
        def fn(u, v):
            a = TAU * u
            c, s = math.cos(a), math.sin(a)
            k = 0.32
            y, z = math.copysign(abs(c) ** k, c) * d, math.copysign(abs(s) ** k, s) * h
            q = clamp(v)
            x = lerp(x0, x1, q)
            e = 1.0 if r == 0 else 1 - 0.16 * max(0.0, 1 - min(q, 1 - q) / r) ** 2.4
            return m @ Vector((x, y * e, z * e))
        b.grid(fn, 64, 24, mat, cap0="flat", cap1="flat")
    slab(-0.36, -0.02, 0.140, 0.115, 0.22, material("Eraser", "#F6A3B5", rough=0.6, spec=0.3))
    slab(-0.09, 0.34, 0.147, 0.121, 0.0, lacquer(BLUE))
    slab(-0.095, -0.045, 0.150, 0.124, 0.0, material("Sleeve edge", CREAM, rough=0.5))
    slab(0.32, 0.37, 0.140, 0.115, 0.5, material("Eraser", "#F6A3B5", rough=0.6, spec=0.3))


def thing_bucket(b):
    tin = material("Bucket", "#F4F1EA", rough=0.3, coat=0.45, spec=0.5)
    m = Matrix.Rotation(0.0, 3, "Y")
    boutique.turned(b, [(0.248, 0.13), (0.262, 0.150), (0.276, 0.143), (0.276, 0.118), (0.262, 0.108), (0.205, -0.30), (0.190, -0.325), (0, -0.325)], tin, (0, 0, 0), 56)
    boutique.turned(b, [(0.2345, -0.09), (0.2375, -0.095), (0.224, -0.19), (0.219, -0.193)], lacquer(BLUE), (0, 0, 0), 56)
    for s in (-1, 1):
        b.ball((s * 0.268, -0.02, 0.085), 0.026, gold(), 16, 10)
    b.tube([Vector((math.cos(math.pi * i / 24) * 0.268, -0.02 - 0.05 * math.sin(math.pi * i / 24), 0.085 + math.sin(math.pi * i / 24) * 0.275)) for i in range(25)], 0.0125, material("Steel", "#C9CDD4", rough=0.25, metal=0.8), 12)
    # the paint: over the brim in front, in three tongues
    pt = paint()

    def flow(u, v):
        a = lerp(-2.62, -0.52, u)
        edge = 0.10 + 0.115 * math.sin(u * TAU * 1.5 + 0.35) ** 2 * (0.65 + 0.5 * math.sin(u * 5 + 1.0))
        z = lerp(0.158, 0.13 - edge, v)
        r = 0.262 + 0.020 if z > 0.10 else 0.205 + (z + 0.30) / 0.41 * 0.057 + 0.016
        k = math.sin(math.pi * clamp(u, 0.0, 1.0)) ** 0.35
        r = lerp(r - 0.022, r, k * (1 - ease(0.86, 1.0, v) * 0.6))
        return Vector((math.cos(a) * r, math.sin(a) * r, z))
    b.grid(flow, 96, 24, pt, closed=False)
    boutique.turned(b, [(0, 0.152), (0.25, 0.152), (0.268, 0.146), (0.27, 0.13)], pt, (0, 0, 0), 56)


def thing_pot(b):
    """A pan of colour from the front: a white dish, the paint standing round and wet in it."""
    dish = material("Dish", "#FDFAF4", rough=0.3, coat=0.5, spec=0.5)
    ring = [Vector((math.cos(TAU * i / 72) * 0.405, 0, math.sin(TAU * i / 72) * 0.405)) for i in range(72)]
    b.tube(ring, 0.055, dish, 16, closed=True, up=(0, -1, 0), squash=0.9)
    b.ball((0, 0.06, 0), (0.395, 0.17, 0.395), material("(paint) pot", "#BDBDBD", rough=0.22, spec=0.35, coat=0.25), 72, 30)


NAMES = [n[6:] for n in list(globals()) if n.startswith("thing_")]


def render(name, size, samples):
    kit.clear()
    b = Piece(name, "torso", "back")
    globals()["thing_" + name](b)
    ob = b.finish(sharp=50)
    kit.studio(samples)
    s = bpy.context.scene
    for o in [o for o in s.collection.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    boutique.area("Key", (-1.6, -2.4, 2.2), 1.3, 62, (1.0, 0.98, 0.95), (0, 0, 0))
    boutique.area("Fill", (2.2, -2.2, 0.2), 1.8, 17, (0.95, 0.97, 1.0), (0, 0, 0))
    boutique.area("Rim", (0.8, 2.0, 1.8), 1.0, 26, (1, 1, 1), (0, 0, 0))
    s.world.node_tree.nodes["Background"].inputs[1].default_value = 0.72
    kit.camera((0, -6, 0), 1.0, size, size)
    cam = s.camera
    if name not in ("pot", "cursor", "brush", "rainbow", "neon"):                      # a look from a little above
        e = 0.20
        cam.location, cam.rotation_euler = (0, -6 * math.cos(e), 6 * math.sin(e)), (math.radians(90) - e, 0, 0)
    s.render.image_settings.color_mode = "RGBA"

    def shoot(path):
        s.render.filepath, s.render.film_transparent = path, True
        bpy.ops.render.render(write_still=True)
    os.makedirs(OUT, exist_ok=True)
    shoot(os.path.join(OUT, name + ".png"))
    mine = [m for m in bpy.data.materials if m.name.startswith("(paint)")]
    if mine:
        for m in bpy.data.materials:
            if m in mine:
                p = m.node_tree.nodes["Principled BSDF"]
                p.inputs["Base Color"].default_value = (0.86, 0.86, 0.86, 1)
            elif m.name == "Glass":                                                    # (one sees the glitter through it)
                m.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = 0.0
            elif m.node_tree:                                                          # everything else only cuts holes
                nt = m.node_tree
                h = nt.nodes.new("ShaderNodeHoldout")
                nt.links.new(h.outputs[0], next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL").inputs["Surface"])
        shoot(os.path.join(OUT, name + "_paint.png"))
    print("THING", name, len(mine))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("names", nargs="*", default=NAMES)
    ap.add_argument("--size", type=int, default=384)
    ap.add_argument("--samples", type=int, default=64)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    for n in a.names or NAMES:
        render(n, a.size, a.samples)
