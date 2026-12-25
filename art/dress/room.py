"""Vishu!'s two rooms, modelled and rendered: the boutique (its rail and shelves hold garments out of wardrobe.blend) and the show's stage.
    ./run.sh --rooms [boutique|stage] [--samples 160] [--size 1920]   -> Assets/Games/Dress/Art/boutique.png, stage.png
Units are torso lengths, the floor at z 0, the doll stands at (0, 0); the camera sees her plane 4.35 high, as the game draws her."""
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit  # noqa: E402
import look  # noqa: E402
import ties  # noqa: E402
from kit import Piece, clamp, ease, lerp, material  # noqa: E402

OUT = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Dress", "Art")
TAU = math.tau
DISTANCE, HIGH, HORIZON = 12.0, 3.74, 0.905
WALL = 3.2


def camera(w, h):
    scene = bpy.context.scene
    c = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(c)
    c.location = (0, -DISTANCE, HIGH)
    c.rotation_euler = (math.radians(90), 0, 0)
    c.data.sensor_fit, c.data.sensor_width = "HORIZONTAL", 36
    c.data.lens = 36 * DISTANCE / (4.35 * 16 / 9)
    c.data.shift_y = (0.5 - HORIZON) * h / w
    scene.camera = c
    scene.render.resolution_x, scene.render.resolution_y = w, h


def box(b, x0, x1, y0, y1, z0, z1, m, r=0.02):
    """A box with softened edges."""
    def fn(u, v):
        # round it horizontally, rounded top and bottom
        k = [(x1 - r, y0), (x1, y0 + r), (x1, y1 - r), (x1 - r, y1), (x0 + r, y1), (x0, y1 - r), (x0, y0 + r), (x0 + r, y0)]
        i = int(round(u * 8)) % 8
        p = k[i]
        rows = [(z1, r), (z1 - r, 0), (z0 + r, 0), (z0, r)]
        z, inn = rows[int(round(v * 3))]
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        return Vector((p[0] - math.copysign(inn, p[0] - cx), p[1] - math.copysign(inn, p[1] - cy), z))
    b.grid(fn, 8, 3, m, cap0="flat", cap1="flat")


def turned(b, profile, m, at=(0, 0, 0), n=64):
    """A round thing from its outline [(radius, z) ...], top first."""
    at = Vector(at)
    k = len(profile) - 1

    def fn(u, v):
        r, z = profile[int(round(v * k))]
        return at + Vector((-math.sin(TAU * u) * r, math.cos(TAU * u) * r, z))
    b.grid(fn, n, k, m, cap0="flat", cap1="flat")


def striped(name, one, two, width):
    m = material(name, one, rough=0.9)
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    co, sep = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(co.outputs["Position"], sep.inputs[0])
    d, f, s = (nt.nodes.new("ShaderNodeMath") for _ in range(3))
    d.operation, f.operation, s.operation = "DIVIDE", "FRACT", "GREATER_THAN"
    d.inputs[1].default_value, s.inputs[1].default_value = width * 2, 0.5
    nt.links.new(sep.outputs[0], d.inputs[0])
    nt.links.new(d.outputs[0], f.inputs[0])
    nt.links.new(f.outputs[0], s.inputs[0])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs["A"].default_value, mix.inputs["B"].default_value = (*kit.srgb(one), 1), (*kit.srgb(two), 1)
    nt.links.new(s.outputs[0], mix.inputs["Factor"])
    nt.links.new(mix.outputs["Result"], p.inputs["Base Color"])
    return m


def planks():
    """A pale wooden floor in broad boards running away from the viewer."""
    m = material("Floorboards", "#C9A184", rough=0.42, spec=0.35)
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Rotation"].default_value = (0, 0, math.radians(90))
    nt.links.new(geo.outputs["Position"], mp.inputs[0])
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Color1"].default_value, br.inputs["Color2"].default_value = (*kit.srgb("#D8B49A"), 1), (*kit.srgb("#CDA58A"), 1)
    br.inputs["Mortar"].default_value = (*kit.srgb("#A67F68"), 1)
    br.inputs["Scale"].default_value, br.inputs["Mortar Size"].default_value = 1.0, 0.006
    br.inputs["Brick Width"].default_value, br.inputs["Row Height"].default_value = 3.1, 0.42
    nt.links.new(mp.outputs[0], br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], p.inputs["Base Color"])
    return m


def garments(want):
    """Garments out of wardrobe.blend: {item: colour} -> {item: [objects]}, coloured."""
    with bpy.data.libraries.load(os.path.join(HERE, "wardrobe.blend")) as (src, dst):
        dst.collections = [c for c in src.collections if c in want]
    out = {}
    for c in dst.collections:
        obs = []
        for o in list(c.objects):
            if o.type != "MESH" or o.name.startswith("body for"):
                continue
            bpy.context.scene.collection.objects.link(o)
            o.location = (0, 0, 0)
            o["item"] = c.name
            obs.append(o)
        out[c.name] = obs
    look.tint(want)
    return out


def hang(obs, at, turn, size=0.62, arms=0.16):
    """A garment as it hangs: the sleeves down, turned on the rail."""
    j = ties.person(lu=arms, lf=arms * 0.6, ru=arms, rf=arms * 0.6)
    M = ties.bones(j)
    for o in obs:
        c = look.pose(o, M)
        c.matrix_world = Matrix.Translation(at) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(size, 4)
        o.hide_render = True


def put(obs, at, turn=0.0, size=1.0, tip=0.0):
    for o in obs:
        c = o.copy()
        c.data = o.data.copy()
        bpy.context.scene.collection.objects.link(c)
        c.matrix_world = Matrix.Translation(at) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Rotation(tip, 4, "X") @ Matrix.Scale(size, 4)
        c.hide_render = False
        o.hide_render = True


def curtain(b, m, x0, x1, y, z0, z1, folds, deep=0.07, tie=None, seed=0.0, nu=160, nv=40):
    """A hanging curtain; `tie` = (height, how far it's drawn toward x0)."""
    def fn(u, v):
        z = lerp(z1, z0, v)
        x = lerp(x0, x1, u)
        if tie:
            k = math.exp(-((z - tie[0]) / 0.9) ** 2) if z > tie[0] else lerp(0.62, 1, math.exp(-((z - tie[0]) / 0.55) ** 2))
            x = lerp(x, x0 + (x - x0) * tie[1], k)
        w = math.sin(u * folds * TAU + seed + 0.9 * math.sin(u * 9 + seed)) + 0.35 * math.sin(u * folds * 2.3 * TAU + z * 0.8 + seed)
        return Vector((x, y + deep * w * lerp(0.6, 1.15, v), z))
    b.grid(fn, nu, nv, m, closed=False)


def boutique():
    wall = striped("Wallpaper", "#E6C5C9", "#E0BBC0", 0.30)
    cream = material("Cream paint", "#F1E8E0", rough=0.55, spec=0.35)
    brass = material("Brass", "#C99A4B", rough=0.30, metal=1.0)
    alcove = material("Alcove", "#D3BEDD", rough=0.95, spec=0.1)
    sheer = material("Sheer curtain", "#F0E4EC", rough=0.9, sheen=0.4)
    rose = material("Rug", "#C97F92", rough=1.0, sheen=0.8, bump=("fleece", 0.05, 0.5))
    podium = material("Podium", "#F4EFEA", rough=0.35, spec=0.4)
    b = Piece("room", "torso", "back")
    # the floor and the wall with its arch
    b.grid(lambda u, v: Vector((lerp(-9, 9, u), lerp(WALL + 1.2, -14, v), 0)), 2, 2, planks(), closed=False)
    R, spring = 2.05, 1.45

    def arch(t, r):
        """Along the opening's edge from the floor on the left over the top: t 0..1."""
        L = spring + math.pi * r / 2
        s = (t * 2 - 1) * L
        if abs(s) > math.pi * r / 2:
            return math.copysign(r, s), spring - (abs(s) - math.pi * r / 2)
        a = s / r
        return math.sin(a) * r, spring + math.cos(a) * r

    def out(t):
        """The wall's far edge in the same direction."""
        x, z = arch(t, R)
        if z <= spring + 1e-6:
            return math.copysign(9, x), z
        a = math.atan2(x, z - spring)
        k = min(9 / max(1e-6, abs(math.sin(a))), 6.0 / max(1e-6, math.cos(a)))
        return math.sin(a) * k, spring + math.cos(a) * k

    def face(u, v):
        x0, z0 = arch(u, R)
        x1, z1 = out(u)
        return Vector((lerp(x0, x1, v), WALL, lerp(z0, z1, v)))
    b.grid(face, 160, 1, wall, closed=False, flip=True)
    # the opening's depth, its moulding, the back of the alcove
    b.grid(lambda u, v: Vector((arch(u, R)[0], WALL + 1.0 * v, arch(u, R)[1])), 160, 1, cream, closed=False)
    b.grid(lambda u, v: Vector((lerp(-3, 3, u), WALL + 1.0, lerp(4.2, 0, v))), 1, 1, alcove, closed=False)
    for r, w, y in ((R + 0.085, 0.085, WALL - 0.03), (R + 0.19, 0.030, WALL - 0.045)):
        path = [Vector((arch(i / 120, r)[0], y, arch(i / 120, r)[1])) for i in range(121)]
        b.tube(path, w, cream, 10, squash=0.55, up=(0, -1, 0))
    # panelling under a rail, a skirting board
    for s in (-1, 1):
        x0, x1 = sorted((s * (R + 0.22), s * 9))
        box(b, x0, x1, WALL - 0.05, WALL + 0.05, 0, 0.98, cream, 0.01)
        box(b, x0, x1, WALL - 0.12, WALL, 0.96, 1.04, cream, 0.02)
        box(b, x0, x1, WALL - 0.10, WALL, 0, 0.17, cream, 0.02)
        for k in range(3):
            a = R + 0.52 + k * 1.52
            c0, c1 = sorted((s * a, s * (a + 1.22)))
            b.tube([Vector(p) for p in ((c0, WALL - 0.055, 0.30), (c1, WALL - 0.055, 0.30), (c1, WALL - 0.055, 0.84), (c0, WALL - 0.055, 0.84), (c0, WALL - 0.055, 0.30))], 0.014, cream, 6, up=(0, -1, 0))
    # sheer curtains, tied back with plain bands
    for s in (-1, 1):
        curtain(b, sheer, s * (R - 0.02), s * 0.25, WALL + 0.45, 0.02, 3.7, 9, tie=(1.55, 0.26), seed=s * 1.3)
        b.tube([Vector((s * (R - 0.02), WALL + 0.36, 1.62)), Vector((s * (R - 0.30), WALL + 0.27, 1.53)), Vector((s * (R - 0.58), WALL + 0.36, 1.56))], 0.055, rose, 10, squash=0.35, up=(0, -1, 0))
    # a round rug, a low round stand
    turned(b, [(0.0, 0.035), (2.0, 0.035), (2.06, 0.02), (2.06, 0.0)], rose, (0, 0.05, 0), 96)
    turned(b, [(0.0, 0.17), (1.10, 0.17), (1.125, 0.16), (1.13, 0.14), (1.13, 0.03), (1.13, 0.0)], podium, (0, 0.05, 0), 96)
    b.tube([Vector((math.sin(TAU * i / 96) * 1.135, 0.05 + math.cos(TAU * i / 96) * 1.135, 0.055)) for i in range(96)], 0.018, brass, 8, closed=True, up=(0, 0, 1))
    # the rail on the left, the garments on it
    y = WALL - 0.75
    x0, x1, z = -4.42, -2.66, 2.86
    for x in (x0 + 0.05, x1 - 0.05):
        b.tube([(x, y, 0.03), (x, y, z)], 0.026, brass, 12)
        b.tube([(x, y - 0.42, 0.03), (x, y + 0.36, 0.03)], 0.026, brass, 12)
    b.tube([(x0 - 0.06, y, z), (x1 + 0.06, y, z)], 0.024, brass, 12)
    wood = material("Hanger", "#D8B896", rough=0.5)
    want = {"top_princess": "#E58FA8", "bottom_ballgown": "#E58FA8", "top_winter": "#7FA6C9", "top_fairy": "#8FC3A2", "bottom_petals": "#8FC3A2", "top_party": "#D9B25A", "bottom_tutu": "#B9A5DA",
            "head_sunhat": "#D9737F", "hand_bag": "#C4604F", "hand_bouquet": "#E58FA8", "head_crown": "#E3B95A"}
    g = garments(want)
    k = 0.60
    rack = ((["top_winter"], -4.16, 1.0), (["top_princess", "bottom_ballgown"], -3.76, 0.72), (["top_party", "bottom_tutu"], -3.30, 0.85), (["top_fairy", "bottom_petals"], -2.92, 0.80))
    for names, x, turn in rack:
        at = Vector((x, y, z - 0.30))
        for n in names:
            hang(g[n], at, turn, k)
        d = Vector((math.cos(turn), math.sin(turn), 0))
        for s in (-1, 1):
            b.tube([at + Vector((0, 0, 0.135)), at + d * (s * 0.12) + Vector((0, 0, 0.11)), at + d * (s * 0.225) + Vector((0, 0, 0.035))], 0.013, wood, 8)
        b.tube([at + Vector((0, 0, 0.13)), at + Vector((0, 0, 0.255)), at + Vector((0, 0.030, 0.300)), at + Vector((0, 0.0, 0.332)), at + Vector((0, -0.030, 0.310))], 0.007, brass, 8)
    # hat boxes under it
    for x, r, h, c, y_ in ((-4.02, 0.36, 0.40, "#EFE3DC", y - 0.02), (-3.22, 0.31, 0.32, "#CDB7DC", y - 0.18)):
        m = material("Hat box " + c, c, rough=0.7)
        turned(b, [(0, h), (r - 0.02, h), (r, h - 0.015), (r + 0.012, h - 0.03), (r + 0.012, h - 0.12), (r - 0.012, h - 0.125), (r - 0.012, 0.01), (r - 0.02, 0)], m, (x, y_, 0), 48)
        b.tube([Vector((x + math.sin(TAU * i / 48) * (r + 0.014), y_ + math.cos(TAU * i / 48) * (r + 0.014), h - 0.105)) for i in range(48)], 0.014, rose, 6, closed=True, up=(0, 0, 1), squash=1.6)
    put(g["head_crown"], Vector((-3.22, y - 0.18, 0.32 - 0.642 * 0.9)), 0.3, 0.9)
    # two shelves on the right, a few things with room round them
    for sz in (2.68, 1.72):
        box(b, 2.78, 4.72, WALL - 0.55, WALL, sz - 0.07, sz, cream, 0.015)
        for x in (3.05, 4.45):
            b.tube([(x, WALL - 0.02, sz - 0.34), (x, WALL - 0.40, sz - 0.08)], 0.014, brass, 8)
    put(g["head_sunhat"], Vector((3.40, WALL - 0.36, 2.68 - 0.505 * 0.80)), 0.3, 0.80)
    vase = material("Vase", "#AFC6CF", rough=0.25, spec=0.5, coat=0.3)
    turned(b, [(0.050, 0.40), (0.062, 0.36), (0.058, 0.32), (0.105, 0.22), (0.120, 0.13), (0.095, 0.04), (0.070, 0.0)], vase, (4.28, WALL - 0.30, 2.68), 40)
    put(g["hand_bouquet"], Vector((4.28, WALL - 0.31, 2.68 + 0.42)), 0.2, 0.95)
    put(g["hand_bag"], Vector((3.25, WALL - 0.30, 1.72 + 0.47)), -0.25, 1.05)
    for i, c in enumerate(("#E9DFD6", "#D7A3AE", "#A9BFD3")):          # folded jumpers
        m = material("Folded " + c, c, rough=0.95, sheen=0.5, bump=("knit", 0.018, 0.4))
        zz = 1.72 + 0.115 * i
        w, d_ = 0.30 - 0.012 * i, 0.20

        def fold(u, v, zz=zz, w=w, d_=d_, i=i):
            a, q = TAU * u, math.pi * clamp(v, 0.02, 0.98)
            x_, y_ = -math.sin(a), math.cos(a)
            kx, ky = math.copysign(abs(x_) ** 0.45, x_), math.copysign(abs(y_) ** 0.45, y_)
            s_ = math.sin(q) ** 0.35
            return Vector((4.18 + kx * w * s_ + 0.01 * i, WALL - 0.30 + ky * d_ * s_, zz + 0.0575 + 0.058 * math.copysign(abs(math.cos(q)) ** 0.7, math.cos(q)) + 0.006 * math.sin(a * 3 + i)))
        b.grid(fold, 64, 14, m, cap0="flat", cap1="flat")
    b.finish()

    room_light(0.42, (1.0, 0.95, 0.92))
    area("Window", (-6.5, -7.5, 6.2), 3.6, 620, (1.0, 0.95, 0.88), (0, 1.5, 1.2))
    area("Fill", (6.0, -8.0, 3.5), 4.0, 170, (0.95, 0.93, 1.0), (0.5, 2, 1.2))
    area("Alcove glow", (0, WALL - 2.4, 3.4), 2.4, 16, (1.0, 0.92, 0.92), (0, WALL + 0.95, 1.6))
    area("Podium", (0, -1.5, 5.6), 1.0, 55, (1.0, 0.97, 0.94), (0, 0.1, 0))


def stage():
    velvet = material("Velvet curtain", "#4A1838", rough=1.0, sheen=0.35, spec=0.0)
    floor = material("Stage floor", "#241726", rough=0.35, spec=0.4)
    white = material("Runway", "#E9E2E6", rough=0.22, spec=0.5, coat=0.4)
    brass = material("Brass", "#C99A4B", rough=0.30, metal=1.0)
    b = Piece("stage", "torso", "back")
    b.grid(lambda u, v: Vector((lerp(-12, 12, u), lerp(9, -14, v), 0)), 2, 2, floor, closed=False)
    curtain(b, velvet, -9, 9, 6.0, 0.0, 7.0, 26, deep=0.16, nu=900, nv=24)
    # the runway: a long low stand coming toward the viewer, a line of light along its edges
    box(b, -1.15, 1.15, -14, 4.6, 0, 0.16, white, 0.02)
    strip = material("Light strip", "#FFF1DE")
    p = strip.node_tree.nodes["Principled BSDF"]
    p.inputs["Emission Color"].default_value, p.inputs["Emission Strength"].default_value = (1.0, 0.80, 0.58, 1), 2.6
    for s in (-1, 1):
        box(b, s * 1.19 - 0.018, s * 1.19 + 0.018, -14, 4.6, 0.10, 0.135, strip, 0.004)
    # the way in: a plain lit arch in the curtain
    R, spring = 1.35, 2.0

    def arch(t, r):
        L = spring + math.pi * r / 2
        s = (t * 2 - 1) * L
        if abs(s) > math.pi * r / 2:
            return math.copysign(r, s), spring - (abs(s) - math.pi * r / 2)
        return math.sin(s / r) * r, spring + math.cos(s / r) * r
    glow = material("Arch light", "#B9808F", rough=1.0, spec=0.0)
    p = glow.node_tree.nodes["Principled BSDF"]
    p.inputs["Emission Color"].default_value, p.inputs["Emission Strength"].default_value = (0.55, 0.20, 0.33, 1), 0.30
    path = [Vector((arch(i / 100, R + 0.10)[0], 5.55, arch(i / 100, R + 0.10)[1])) for i in range(101)]
    b.tube(path, 0.12, brass, 12, squash=0.8, up=(0, -1, 0))
    b.tube([q + Vector((0, -0.11, 0)) for q in path], 0.022, strip, 8, up=(0, -1, 0))

    def fill(u, v):
        x = lerp(-R, R, u)
        return Vector((x, 5.62, lerp(spring + math.sqrt(max(0, R * R - x * x)), 0, v)))
    b.grid(fill, 100, 8, glow, closed=False)
    b.finish()
    room_light(0.05, (0.55, 0.40, 0.75))
    for x, c, e in ((-5.5, (1.0, 0.45, 0.72), 300), (5.5, (0.62, 0.48, 1.0), 300), (-2.6, (1.0, 0.62, 0.78), 90), (2.6, (0.80, 0.62, 1.0), 90)):
        area("Curtain wash", (x, 3.4, 0.4), 0.5, e, c, (x * 0.95, 6.0, 4.2))
    area("Spot", (0, -3.5, 7.5), 0.8, 420, (1.0, 0.96, 0.94), (0, 0, 0))


def room_light(strength, colour):
    w = bpy.data.worlds.new("Room")
    bpy.context.scene.world = w
    w.use_nodes = True
    n = w.node_tree.nodes["Background"]
    n.inputs[0].default_value, n.inputs[1].default_value = (*colour, 1), strength


def area(name, at, size, power, colour, to):
    L = bpy.data.lights.new(name, "AREA")
    L.shape, L.size, L.energy, L.color = "DISK", size, power, colour
    o = bpy.data.objects.new(name, L)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("rooms", nargs="*", default=["boutique", "stage"])
    ap.add_argument("--samples", type=int, default=160)
    ap.add_argument("--size", type=int, default=1920)
    ap.add_argument("--out", default=OUT)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    for name in a.rooms:
        kit.clear()
        globals()[name]()
        world = bpy.context.scene.world
        lights = [o for o in bpy.context.scene.collection.objects if o.type == "LIGHT"]
        kit.studio(a.samples)                       # the renderer's settings; its own lights and sky aren't these rooms'
        for o in [o for o in bpy.context.scene.collection.objects if o.type == "LIGHT" and o not in lights]:
            bpy.data.objects.remove(o)
        bpy.context.scene.world = world
        camera(a.size, a.size * 9 // 16)
        bpy.context.scene.view_settings.view_transform = "Standard"
        bpy.context.scene.cycles.max_bounces = 8
        kit.shoot(os.path.abspath(os.path.join(a.out, name + ".png")))
        print("ROOM", name)
