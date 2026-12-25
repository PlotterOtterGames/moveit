"""Pikturo!'s room, modelled and rendered as Vishu!'s boutique was (art/dress/room.py: the same daylight, floor and panelling): a butter-yellow
studio, the easel with its board in the middle, a window, a shelf, two frames that the game hangs the child's own pictures in.
    ./run.sh --room [--samples 160]     -> Assets/Games/Paint/Art/paint_room.png and paint_room.json (where paper and frames are)
One unit = 480 px of a 1080 px tall screen at the paper (the game's torso length), the floor at z 0, the paper's front at y 0. The picture is wider
than 16 : 9 (2240 x 1080): the game shows its middle."""
import argparse
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "dress")]
import kit  # noqa: E402
import room as boutique  # noqa: E402  (art/dress)
from kit import Piece, lerp, material  # noqa: E402

OUT = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Paint", "Art")
TAU = math.tau
W, H, U = 2240, 1080, 480.0
DISTANCE, EYE, WALL = 6.0, 1.42, 2.2
# the paper on the screen (PaintGame.Layout: 1.1 to either side, 0.87 above the shoulders at 578 .. 0.78 below)
PAPER = (960 - 528, 578 - 0.87 * 480, 1056, 792)
FRAMES = [(1756, 178, 136, 102), (1756, 334, 136, 102)]


def at(px, py, y):
    """The place `y` behind the paper that shows at a pixel of the 1920 x 1080 screen."""
    k = (DISTANCE + y) / DISTANCE
    return Vector(((px - 960) / U * k, y, EYE + ((1080 - py) / U - EYE) * k))


def camera():
    s = bpy.context.scene
    c = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    s.collection.objects.link(c)
    c.location, c.rotation_euler = (0, -DISTANCE, EYE), (math.radians(90), 0, 0)
    wide = W / U
    c.data.sensor_fit, c.data.sensor_width = "HORIZONTAL", 36
    c.data.lens = 36 * DISTANCE / wide
    c.data.shift_y = (H / U / 2 - EYE) / wide
    s.camera = c
    s.render.resolution_x, s.render.resolution_y = W, H


def build():
    box, turned, curtain = boutique.box, boutique.turned, boutique.curtain
    wall = boutique.striped("Wallpaper", "#F2E0B8", "#EED9AC", 0.21)
    cream = material("Cream paint", "#F5EEE2", rough=0.55, spec=0.35)
    wood = material("Easel wood", "#DDB083", rough=0.45, spec=0.4, coat=0.15)
    dark = material("Easel ledge", "#CF9F70", rough=0.45, spec=0.4, coat=0.15)
    steel = material("Clip", "#3C7DD2", rough=0.35, spec=0.5, coat=0.5)
    brass = material("Brass", "#C99A4B", rough=0.30, metal=1.0)
    white = material("Paper", "#FDF9F1", rough=0.95, spec=0.1)
    rug = material("Rug", "#6F9FD8", rough=1.0, sheen=0.7, bump=("fleece", 0.035, 0.5))
    b = Piece("room", "torso", "back")
    floor = boutique.planks()
    br = next(n for n in floor.node_tree.nodes if n.type == "TEX_BRICK")
    br.inputs["Brick Width"].default_value, br.inputs["Row Height"].default_value, br.inputs["Mortar Size"].default_value = 1.9, 0.215, 0.0035
    b.grid(lambda u, v: Vector((lerp(-7, 7, u), lerp(WALL + 0.1, -7, v), 0)), 2, 2, floor, closed=False)
    b.grid(lambda u, v: Vector((lerp(-7, 7, u), WALL, lerp(4.2, 0, v))), 1, 1, wall, closed=False)
    # panelling, a rail, a skirting board
    R = 0.60
    box(b, -7, 7, WALL - 0.03, WALL + 0.05, 0, R, cream, 0.01)
    box(b, -7, 7, WALL - 0.075, WALL, R - 0.015, R + 0.045, cream, 0.015)
    box(b, -7, 7, WALL - 0.065, WALL, 0, 0.12, cream, 0.015)
    for k in range(-5, 5):
        c0, c1 = k * 1.02 + 0.07, k * 1.02 + 0.95
        b.tube([Vector(p) for p in ((c0, WALL - 0.035, 0.21), (c1, WALL - 0.035, 0.21), (c1, WALL - 0.035, 0.50), (c0, WALL - 0.035, 0.50), (c0, WALL - 0.035, 0.21))], 0.010, cream, 6, up=(0, -1, 0))
    # the rug
    turned(b, [(0.0, 0.030), (1.80, 0.030), (1.845, 0.018), (1.85, 0.0)], rug, (0, 0.62, 0), 128)
    # the window on the left: a white frame, sky behind, a sheer curtain
    sky = material("Sky", "#A9CDE8", rough=1.0, spec=0.0)
    p = sky.node_tree.nodes["Principled BSDF"]
    p.inputs["Emission Color"].default_value, p.inputs["Emission Strength"].default_value = (*kit.srgb("#CFE4F2"), 1), 0.44
    x0, x1, z0, z1 = -4.3, -2.50, 0.92, 2.62
    b.grid(lambda u, v: Vector((lerp(x0, x1, u), WALL - 0.004, lerp(z1, z0, v))), 1, 1, sky, closed=False)
    w = 0.055
    for a, c, e, f in ((x0, x1, z0 - w, z0 + 0.02), (x0, x1, z1 - 0.02, z1 + w), (x1 - 0.02, x1 + w, z0 - w, z1 + w), (x0, x1, 1.72, 1.765), (-3.27, -3.225, z0, z1)):
        box(b, a, c, WALL - 0.075, WALL, e, f, cream, 0.012)
    box(b, x0, x1 + 0.13, WALL - 0.17, WALL, z0 - 0.10, z0 - 0.05, cream, 0.014)
    # the shelf on the right with its pots
    s = at(1757, 604, WALL)
    sz, sx = s.z, at(1748, 640, WALL).x
    box(b, sx, sx + 1.7, WALL - 0.30, WALL, sz - 0.035, sz, cream, 0.012)
    for x in (sx + 0.10, sx + 0.95):
        b.tube([(x, WALL - 0.02, sz - 0.19), (x, WALL - 0.22, sz - 0.04)], 0.010, brass, 8)
    jar = material("Jar", "#7FB0DF", rough=0.25, spec=0.5, coat=0.4)
    turned(b, [(0.062, 0.165), (0.070, 0.160), (0.070, 0.150), (0.066, 0.14), (0.074, 0.05), (0.066, 0.004), (0.0, 0.0)], jar, (sx + 0.115, WALL - 0.15, sz), 40)
    for i, (dx, lean, c, h) in enumerate(((-0.030, -0.13, "#E9604B", 0.25), (0.005, 0.02, "#F3BE45", 0.29), (0.034, 0.16, "#5AAE6A", 0.24))):
        q = Vector((sx + 0.115 + dx, WALL - 0.15 + 0.012 * (i - 1), sz + 0.06))
        d = Vector((lean, 0, 1)).normalized()
        b.tube([q, q + d * h * 0.62], 0.0085, material("Handle " + c, c, rough=0.35, coat=0.3), 10)
        b.tube([q + d * h * 0.60, q + d * h * 0.74], 0.0105, brass, 10)
        b.tube([q + d * h * 0.73, q + d * h * 0.83, q + d * h * 0.93, q + d * h], [0.0105, 0.016, 0.011, 0.002], material("Bristle", "#F1DFBA", rough=0.8), 10)
    for x, c, r, h in ((0.295, "#EF6A55", 0.062, 0.105), (0.445, "#F5C24C", 0.056, 0.085)):
        pot(b, Vector((sx + x, WALL - 0.15, sz)), r, h, c, cream)
    # the easel: two legs in front, the third behind, the board, the ledge (no clamp on top: the buttons are there)
    for s_ in (-1, 1):
        b.tube([(s_ * 0.80, 0.10, 0.0), (s_ * 0.67, 0.10, 1.85)], 0.040, wood, 12, squash=0.75, up=(0, -1, 0))
    b.tube([(0, 1.05, 0.0), (0, 0.16, 1.85)], 0.036, wood, 12)
    x, y, wd, hg = PAPER
    l, r = (x - 960) / U, (x + wd - 960) / U
    t, u = (1080 - y) / U, (1080 - y - hg) / U
    m = 0.058
    boutique.box(b, l - m, r + m, 0.012, 0.055, u - m, t + m, wood, 0.022)
    boutique.box(b, l, r, 0.004, 0.014, u, t, white, 0.0015)
    boutique.box(b, l - m - 0.02, r + m + 0.02, -0.095, 0.05, u - m - 0.052, u - m + 0.010, dark, 0.016)
    # three crayons lying on the ledge
    z = u - m + 0.010
    for cx, L, c in ((-0.86, 0.17, "#F3BE45"), (-0.62, 0.14, "#E9604B"), (0.74, 0.16, "#5AAE6A")):
        mm = material("Crayon " + c, c, rough=0.5, spec=0.3)
        b.tube([(cx, -0.045, z + 0.015), (cx + L, -0.050, z + 0.015), (cx + L + 0.004, -0.050, z + 0.015), (cx + L + 0.036, -0.051, z + 0.013)], [0.0155, 0.0155, 0.011, 0.003], mm, 14)
        b.tube([(cx + 0.02, -0.0452, z + 0.0152), (cx + L - 0.02, -0.0498, z + 0.0152)], 0.0165, material("Crayon paper " + c, c, rough=0.95), 14)
    # the frames for the child's own pictures
    for fx, fy, fw, fh in FRAMES:
        a, c = at(fx, fy + fh, WALL - 0.02), at(fx + fw, fy, WALL - 0.02)
        e = 0.030
        for q in ((a.x - e, c.x + e, a.z - e, a.z), (a.x - e, c.x + e, c.z, c.z + e), (a.x - e, a.x, a.z - e, c.z + e), (c.x, c.x + e, a.z - e, c.z + e)):
            boutique.box(b, q[0], q[1], WALL - 0.045, WALL, q[2], q[3], wood, 0.010)
        boutique.box(b, a.x, c.x, WALL - 0.022, WALL, a.z, c.z, white, 0.001)
    # a round stool with two pots of paint, front right
    q = Vector((1.76, 0.55, 0))
    top = 0.36
    turned(b, [(0, top), (0.205, top), (0.222, top - 0.010), (0.226, top - 0.028), (0.215, top - 0.05), (0, top - 0.05)], wood, q, 64)
    for a in (0.5, 0.5 + TAU / 3, 0.5 + 2 * TAU / 3):
        d = Vector((math.cos(a), math.sin(a), 0))
        b.tube([q + d * 0.13 + Vector((0, 0, top - 0.05)), q + d * 0.215], 0.021, wood, 10)
    pot(b, q + Vector((-0.085, -0.02, top)), 0.088, 0.135, "#3C7DD2", cream, drip=True)
    pot(b, q + Vector((0.115, 0.03, top)), 0.072, 0.105, "#EE7FAE", cream)
    b.finish(sharp=40)
    boutique.room_light(0.50, (1.0, 0.96, 0.90))
    boutique.area("Window light", (-4.6, -4.4, 4.2), 2.4, 330, (1.0, 0.95, 0.86), (0, 1.0, 0.6))
    boutique.area("Fill", (4.2, -5.0, 2.4), 3.0, 78, (0.95, 0.95, 1.0), (0.3, 1.5, 0.8))


def pot(b, q, r, h, colour, cream, drip=False):
    """A pot of paint, as bright as what's in it: a cream rim, and (drip) paint that ran over it."""
    tin = material("Pot " + colour, colour, rough=0.30, spec=0.5, coat=0.4)
    paint = material("Paint " + colour, colour, rough=0.12, spec=0.6, coat=0.6)
    boutique.turned(b, [(r * 0.99, h - 0.030), (r, h - 0.034), (r, 0.010), (r * 0.95, 0.0), (0, 0)], tin, q, 48)
    boutique.turned(b, [(r * 0.90, h - 0.014), (r * 0.94, h), (r * 1.03, h), (r * 1.055, h - 0.010), (r * 1.055, h - 0.026), (r * 1.02, h - 0.034), (r * 0.9, h - 0.034)], cream, q, 48)
    boutique.turned(b, [(0, h - 0.004), (r * 0.90, h - 0.004), (r * 0.94, h - 0.010)], paint, q, 48)
    if drip:
        for a, L in ((-1.85, 0.42), (-1.52, 0.22), (-1.22, 0.33)):
            d = Vector((math.cos(a), math.sin(a), 0))
            b.tube([q + d * r * 0.90 + Vector((0, 0, h + 0.002)), q + d * r * 1.05 + Vector((0, 0, h - 0.002)), q + d * r * 1.075 + Vector((0, 0, h * (1 - L * 0.6))), q + d * r * 1.07 + Vector((0, 0, h * (1 - L)))],
                   [0.015, 0.015, 0.012, 0.014], paint, 12)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--samples", type=int, default=160)
    ap.add_argument("--part", type=float, default=1.0, help="smaller, for a look")
    ap.add_argument("--out", default=OUT)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    kit.clear()
    build()
    s = bpy.context.scene
    world, lights = s.world, [o for o in s.collection.objects if o.type == "LIGHT"]
    kit.studio(a.samples)
    for o in [o for o in s.collection.objects if o.type == "LIGHT" and o not in lights]:
        bpy.data.objects.remove(o)
    s.world = world
    camera()
    s.render.resolution_percentage = int(100 * a.part)
    s.cycles.max_bounces = 8
    kit.shoot(os.path.abspath(os.path.join(a.out, "paint_room.png")))
    if a.part == 1.0:
        json.dump({"size": [W, H], "paper": PAPER, "frames": FRAMES}, open(os.path.join(a.out, "paint_room.json"), "w"))
    print("ROOM done")
