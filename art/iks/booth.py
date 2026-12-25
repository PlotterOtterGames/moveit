"""Iks!'s photo booth (2026-12-25), modelled and rendered as Pikturo!'s room was (art/paint/studio.py, art/dress/room.py): a teal booth seen from the front, a
cream frame round the mirror in which the game shows the camera's picture, three lamps over it, a mustard curtain with a bit of floor on the left where the
living paintbrush stands, on the right the slot the strip of photos comes out of.
    ./run.sh [--samples 160] [--part 0.4]   -> Assets/Games/Iks/Art/iks_booth.png, iks_lamps.png (the same lamps, lit) and iks_booth.json
One unit = 480 px of a 1080 px tall screen at the booth's front (y 0), the floor at z 0. The picture is wider than 16 : 9 (2240 x 1080): the game shows its middle."""
import argparse
import json
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "dress"), os.path.join(HERE, "..", "paint")]
import kit  # noqa: E402
import room as boutique  # noqa: E402  (art/dress)
import studio  # noqa: E402  (art/paint: the camera, the same measure)
from kit import Piece, lerp, material  # noqa: E402

OUT = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Iks", "Art")
W, H, U = studio.W, studio.H, studio.U
# on the screen (px of 1920 x 1080; IksGame reads them from iks_booth.json)
MIRROR = (312, 64, 1296, 972)
LAMPS = [(876, 33), (960, 33), (1044, 33)]
LAMP_R = 22
SLOT = (1764, 66)          # the middle of the slot the strip hangs from
STAND = (152, 1046)        # the brush's feet


def X(px):
    return (px - 960) / U


def Z(py):
    return (1080 - py) / U


def rounded(b, x0, x1, z0, z1, r, wide, y0, y1, m, n=10):
    """A frame with round corners: its inside at x0 .. z1 (sharp there, the picture fills it), `wide` broad, from y0 (front) to y1."""
    def ring(d, rr):
        pts = []
        for cx, cz, a0 in ((x1, z1, 0), (x0, z1, 90), (x0, z0, 180), (x1, z0, 270)):
            for k in range(n + 1):
                a = math.radians(a0 + 90 * k / n)
                pts.append((cx + math.cos(a) * rr + math.copysign(1, math.cos(math.radians(a0 + 45))) * (d - rr), cz + math.sin(a) * rr + math.copysign(1, math.sin(math.radians(a0 + 45))) * (d - rr)))
        return pts
    s = 0.012
    s = min(s, wide / 3)
    rows = [(0.0, 0.0, y1), (0.0, 0.0, y0 + s), (s, s, y0), (wide - s, r - s, y0), (wide, r, y0 + s), (wide, r, y1)]
    rings = [[Vector((px, y, pz)) for px, pz in ring(d, max(rr, 0.0))] for d, rr, y in rows]
    k = len(rings[0])
    b.grid(lambda u, v: rings[int(round(v * (len(rows) - 1)))][int(round(u * k)) % k], k, len(rows) - 1, m)


def build(lit=False):
    box, turned, curtain = boutique.box, boutique.turned, boutique.curtain
    teal = material("Booth", "#7CC4B8", rough=0.42, spec=0.4, coat=0.25)
    deep = material("Booth groove", "#5DAA9E", rough=0.5, spec=0.3)
    cream = material("Cream lacquer", "#F8F0E1", rough=0.30, spec=0.45, coat=0.5)
    brass = material("Brass", "#D2A24C", rough=0.26, metal=1.0)
    mustard = material("Curtain", "#F0B23A", rough=1.0, sheen=0.6, spec=0.05)
    dark = material("Inside", "#4C6E74", rough=0.9)
    white = material("Mirror", "#DCE9E6", rough=0.9, spec=0.1)
    slot = material("Slot", "#3B3340", rough=0.8)
    b = Piece("booth", "torso", "back")
    l, r, t, u = X(MIRROR[0]), X(MIRROR[0] + MIRROR[2]), Z(MIRROR[1]), Z(MIRROR[1] + MIRROR[3])
    niche = (X(-140), X(262))                                   # the curtain's opening on the left
    F = Z(1052)                                                 # the floor's edge at the booth's front
    # the front, round the mirror and the niche
    for x0, x1, z0, z1 in ((niche[1], l, 0.0, 2.6), (r, 3.2, 0.0, 2.6), (l - 0.02, r + 0.02, t, 2.6), (l - 0.02, r + 0.02, -0.4, u), (-3.4, niche[0], 0.0, 2.6)):
        b.grid(lambda p, q: Vector((lerp(x0, x1, p), 0.0, lerp(z1, z0, q))), 1, 1, teal, closed=False)
    b.grid(lambda p, q: Vector((lerp(l, r, p), 0.03, lerp(t, u, q))), 1, 1, white, closed=False)
    rounded(b, l, r, u, t, 0.050, 0.046, -0.060, 0.035, cream)
    # the panel on the right: a shallow groove round where the strip hangs, the slot in a cream plate over it
    sx, sz = X(SLOT[0]), Z(SLOT[1])
    hw = 0.285
    rounded(b, sx - hw, sx + hw, Z(1034), Z(20), 0.05, 0.012, -0.010, 0.01, deep)
    box(b, sx - 0.272, sx + 0.272, -0.050, 0.02, sz - 0.052, sz + 0.052, cream, 0.018)
    box(b, sx - 0.245, sx + 0.245, -0.054, -0.030, sz - 0.022, sz - 0.004, slot, 0.004)
    for q in (-0.252, 0.252):
        b.ball(Vector((sx + q, -0.052, sz + 0.030)), 0.011, brass, 12, 6)
    # the lamps in their brass rings, in a cream bar over the frame
    m = (LAMPS[0][0] + LAMPS[2][0]) / 2
    box(b, X(m - 134), X(m + 134), -0.085, 0.02, Z(62), Z(4), cream, 0.026)
    for px, py in LAMPS:
        c = Vector((X(px), -0.085, Z(py)))
        R = LAMP_R / U
        # a ring lying on the front (its axis toward the viewer), the glass a half ball
        ring = [(R * 1.02, 0.006), (R * 1.10, 0.020), (R * 1.24, 0.020), (R * 1.32, 0.008), (R * 1.32, -0.012)]
        b.grid(lambda p, q: (lambda rr: c + Vector((math.cos(math.tau * p) * rr[0], -rr[1], math.sin(math.tau * p) * rr[0])))(ring[int(round(q * 4))]), 48, 4, brass)
        glass = material("Lamp lit", "#FFD36B", rough=0.25, spec=0.5) if lit else material("Lamp", "#EADFC9", rough=0.16, spec=0.6, coat=0.7)
        if lit:
            e = glass.node_tree.nodes["Principled BSDF"]
            e.inputs["Emission Color"].default_value, e.inputs["Emission Strength"].default_value = (1.0, 0.62, 0.16, 1), 2.2
        b.grid(lambda p, q: c + Vector((math.cos(math.tau * p) * math.sin(q * math.pi / 2) * R * 1.04, -math.cos(q * math.pi / 2) * R * 0.8, math.sin(math.tau * p) * math.sin(q * math.pi / 2) * R * 1.04)), 48, 12, glass)
    # the niche: its dark inside, a floor of boards that comes out to the viewer, the curtain drawn to the left on a brass rail
    b.grid(lambda p, q: Vector((lerp(niche[0] - 0.4, niche[1] + 0.4, p), 1.0, lerp(2.6, 0, q))), 1, 1, dark, closed=False)
    for x, y in ((niche[1], 1.0), (niche[0], 1.0)):
        b.grid(lambda p, q: Vector((x, lerp(0, y, p), lerp(2.6, 0, q))), 1, 1, deep, closed=False)
    b.grid(lambda p, q: Vector((lerp(-3.4, 3.2, p), lerp(1.0, -1.2, q), F)), 2, 2, boutique.planks(), closed=False)
    box(b, niche[1] - 0.012, niche[1] + 0.040, -0.040, 0.03, F, 2.6, cream, 0.014)
    curtain(b, mustard, niche[0] - 0.1, niche[1] - 0.01, 0.26, F + 0.01, Z(26), 10, deep=0.050, seed=1.3, nu=420, nv=48)
    b.tube([(niche[0] - 0.2, 0.20, Z(22)), (niche[1], 0.20, Z(22))], 0.017, brass, 14)
    b.finish(sharp=40)
    boutique.room_light(0.62, (1.0, 0.97, 0.92))
    boutique.area("Key", (-3.4, -5.0, 4.6), 2.6, 300, (1.0, 0.95, 0.87), (0, 0, 1.0))
    boutique.area("Fill", (4.0, -5.0, 1.8), 3.0, 90, (0.93, 0.96, 1.0), (0.4, 0, 1.0))


def shoot(a, name, lit, window=None):
    kit.clear()
    build(lit)
    s = bpy.context.scene
    world, lights = s.world, [o for o in s.collection.objects if o.type == "LIGHT"]
    kit.studio(a.samples)
    for o in [o for o in s.collection.objects if o.type == "LIGHT" and o not in lights]:
        bpy.data.objects.remove(o)
    s.world = world
    studio.camera()
    s.render.resolution_percentage = int(100 * a.part)
    s.cycles.max_bounces = 8
    s.render.use_border = s.render.use_crop_to_border = window is not None
    if window:
        x, y, w, h = window
        s.render.border_min_x, s.render.border_max_x = (x + 160) / W, (x + 160 + w) / W
        s.render.border_min_y, s.render.border_max_y = 1 - (y + h) / H, 1 - y / H
    kit.shoot(os.path.abspath(os.path.join(a.out, name)))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--samples", type=int, default=160)
    ap.add_argument("--part", type=float, default=1.0, help="smaller, for a look")
    ap.add_argument("--only", choices=["booth", "lamps"])
    ap.add_argument("--out", default=OUT)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    # (the lit lamps with what they throw on the bar round them)
    lamps = (LAMPS[0][0] - 60, 0, LAMPS[2][0] - LAMPS[0][0] + 120, 64)
    if a.only != "lamps":
        shoot(a, "iks_booth.png", False)
    if a.only != "booth":
        shoot(a, "iks_lamps.png", True, lamps)
    json.dump({"size": [W, H], "mirror": MIRROR, "lamps": lamps, "slot": SLOT, "stand": STAND}, open(os.path.join(a.out, "iks_booth.json"), "w"))
    print("BOOTH done")
