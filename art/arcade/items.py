"""Lunapark!'s machines and things as code (Blender 5.1, headless; build.py --items), the rework of 2026-11-22. Each is
its own mesh with its pivot at the origin (the game places, turns and scales them), in Unity coordinates, sized for the
chibis (1.52 m tall, a 0.34 m arm) and the booths' stage maps (ArcadeWorld: a torso length of the player is ~0.55 m at
Fruta!'s, ~0.5 m at Godit!'s):

    Godit_Cabinet, Godit_CabinetSmall   the whack-a-mole cabinet (five holes in a row; the small one for two players side
                                        by side), pivot on the floor under the table's middle, the holes along x at
                                        HOLES / HOLES_SMALL, the table top at TABLE_Y
    Godit_Mole, Godit_MoleGold, Godit_Hedgehog, Godit_MoleDizzy, Godit_MoleGoldDizzy   pivot at the hole (the table's
                                        top): up out of it at y 0, hidden below -0.36
    Godit_Mallet                        a soft toy mallet: pivot in the head's middle, the head along x, the handle up y
    Fruta_<Kind>, Fruta_<Kind>_Half     Apple Orange Melon Banana Berry Pear Star Bomb; the halves keep +x, cut at x 0
    Fruta_Splat                         a juice splat (white: the game tints it)
    Kap_Candy0..3, Kap_Lollipop, Kap_Floss, Kap_Basket, Kap_Cloud
    Item_Star, Item_Bomb, Item_Balloon0..3   shared by Kap! and Zogu!; Item_StarCoral, Item_StarSky: each player's own
                                        stars in Zogu! for two
    Zogu_Bird0/1, Zogu_Wing0L/0R/1L/1R  the players' birds (coral, sky): the wings' pivots at their shoulders
    Zogu_Ring                           a ring to fly through
    Zogu_Pole                           an obstacle (2026-11-23): a striped tent pole, pivot at its top (the rules' top),
                                        reaching 14 m down out of the picture, a pennant and a lamp at its head
    Zogu_HotAir0..2                     an obstacle: a hot-air balloon, pivot in its envelope's middle (FlapRules: the
                                        envelope 0.88 x 1.12 m round it, the basket's bottom 2.08 m below)
    Zogu_Clouds, Zogu_Fair, Zogu_Hills  the flight's scenery strips (tiled along x every ZOGU_TILE metres); the clouds far
                                        behind and high (near the bird's lane they read as things in its way)
    Koshi_Machine                       the basketball machine: pivot on the floor at its front middle, the lane to +z
    Koshi_Hoop, Koshi_Ball              the hoop (pivot at the rim's middle) slides along x; the ball
    Muri_Post, Muri_Beam38, Muri_Beam42 the moving wall's padded frame (the panel and its holes are drawn by the game)
    Plush_0..7                          the prizes: dinosaur, teddy, bunny, kitten, unicorn, octopus, panda, duck
"""

import math

from mathutils import Vector

from common import (C, FastBuild, U, ball, box, bulb, bulbs_along, circle, clear, clip_x, col, cone_y, cyl, disc, egg,
                    finish, kit, lump, mix, prism, rbox, ring_pts, rng, shade, slab, star, ta, tint, torus, tube)

COLL = "ArcadeItems"

TABLE_Y = 0.8
HOLES = (-0.64, -0.32, 0.0, 0.32, 0.64)
HOLES_SMALL = (-0.52, -0.26, 0.0, 0.26, 0.52)
HOLE_R = 0.12
ZOGU_TILE = 40.0
RIM_Y = 1.95          # the hoop's rim above the floor, at the machine's back (KOSHI_BACK)
KOSHI_BACK = 2.7


# ------------------------------------------------------------------------------------------------- Godit!

def cabinet(coll, name, holes, width):
    B = FastBuild(name)
    depth = 0.62
    # the body: the booth's coral with a cream table top, a dark kick plate, gold corners
    B.add(rbox((0, TABLE_Y / 2 - 0.02, 0), (width, TABLE_Y - 0.04, depth), power=7.0), C["coral"])
    B.add(box((0, 0.06, -depth / 2 + 0.02), (width - 0.08, 0.12, 0.04)), C["night"])
    B.add(rbox((0, TABLE_Y - 0.02, 0), (width + 0.08, 0.08, depth + 0.08), power=8.0), C["cream"])
    B.add(box((0, TABLE_Y - 0.065, -depth / 2 - 0.035), (width + 0.1, 0.03, 0.03)), C["gold"])
    # the front: a rounded cream panel with a mole's face painted in big, a row of bulbs on top
    B.add(rbox((0, 0.42, -depth / 2 - 0.005), (width - 0.3, 0.42, 0.03), power=8.0), C["cream"])
    B.add(rbox((0, 0.42, -depth / 2 - 0.02), (width - 0.42, 0.32, 0.02), power=8.0), tint("coral", "white", 0.25))
    for k in range(5):
        x = -0.36 * (width - 0.5) / 1.4 * 2 + k * 0.36 * (width - 0.5) / 1.4
        B.add(disc((x, 0.42, -depth / 2 - 0.035), 0.075, (0, 0, -1), n=16, thick=0.02), C["night"])
        B.add(disc((x, 0.42, -depth / 2 - 0.047), 0.05, (0, 0, -1), n=12, thick=0.01), C["sun"], glow=0.7)
    bulbs_along(B, [(-width / 2 + 0.08, TABLE_Y - 0.11, -depth / 2 - 0.04), (width / 2 - 0.08, TABLE_Y - 0.11, -depth / 2 - 0.04)],
                0.12, r=0.028)
    # the holes: dark wells with gold rims
    for x in holes:
        B.add(disc((x, TABLE_Y + 0.022, 0), HOLE_R, (0, 1, 0), n=20, thick=0.004), C["night"])
        B.add(torus((x, TABLE_Y + 0.025, 0), HOLE_R + 0.012, 0.016, axis="y", segs=6, n=20), C["gold"])
    # corner posts with little globes
    for s in (-1, 1):
        B.add(cyl((s * (width / 2 + 0.02), 0.0, -depth / 2 + 0.03), 0.035, TABLE_Y + 0.04, segs=8), C["gold_dark"])
        B.add(ball((s * (width / 2 + 0.02), TABLE_Y + 0.08, -depth / 2 + 0.03), 0.05, segs=8, rings=6), col("bulb_warm"), glow=1.0)
    return finish(B, coll)


def mole(coll, name, fur, belly, hat, dizzy=False, crown=False, sparkle=False):
    B = FastBuild(name)
    # the body comes up out of the hole: a tall soft capsule, the belly in front (facing -z, the camera)
    B.add(egg((0, -0.12, 0), (0.1, 0.27, 0.09), segs=16, rings=12), fur, glow=0.2 if sparkle else 0.0)
    B.add(egg((0, -0.04, -0.05), (0.072, 0.15, 0.05), segs=12, rings=8), belly)
    B.add(egg((0, 0.06, -0.075), (0.05, 0.036, 0.04), segs=12, rings=8), belly)
    B.add(ball((0, 0.075, -0.115), 0.022, segs=10, rings=7), C["nose"])
    for s in (-1, 1):
        if dizzy:
            for a in (35, -35):
                B.add(box((s * 0.04, 0.12, -0.082), (0.04, 0.009, 0.01), roll=a), C["black"])
        else:
            B.add(ball((s * 0.04, 0.12, -0.075), 0.017, segs=8, rings=6), C["black"])
            B.add(ball((s * 0.04 + 0.006, 0.127, -0.09), 0.0055, segs=6, rings=4), C["white"])
        B.add(ball((s * 0.07, 0.07, -0.07), 0.015, segs=6, rings=4), C["pink"])
        # little paws on the hole's rim
        B.add(egg((s * 0.085, -0.015, -0.07), (0.035, 0.022, 0.03), segs=8, rings=6), belly)
    if dizzy:
        B.add(egg((0, 0.035, -0.095), (0.022, 0.018, 0.01), segs=8, rings=6), C["red"])
    else:
        B.add(box((0, 0.042, -0.106), (0.022, 0.016, 0.006)), C["white"])
    if crown:
        B.add(cyl((0, 0.17, 0), 0.075, 0.035, segs=14), C["gold"])
        for k in range(5):
            a = 2 * math.pi * k / 5 + math.pi / 2
            B.add(cone_y((math.cos(a) * 0.06, 0.2, math.sin(a) * 0.06 - 0.01), 0.022, 0.055, segs=6), C["gold"])
            B.add(ball((math.cos(a) * 0.06, 0.26, math.sin(a) * 0.06 - 0.01), 0.011, segs=6, rings=4), C["coral"], glow=0.5)
    else:
        B.add(egg((0, 0.16, 0.005), (0.088, 0.065, 0.083), segs=14, rings=7), hat)
        B.add(cyl((0, 0.14, -0.012), 0.1, 0.012, segs=16), shade(hat, 0.82))
        B.add(cyl((0, 0.185, -0.08), 0.018, 0.012, segs=8, axis=(0, 0, -1)), col("bulb"), glow=1.0)
    return finish(B, coll, ground=False)


def hedgehog(coll):
    B = FastBuild("Godit_Hedgehog")
    B.add(egg((0, -0.1, 0.0), (0.105, 0.24, 0.095), segs=16, rings=12), C["mole_belly"])
    R = rng(4)
    # spikes all over its back and top (not over the face)
    for k in range(70):
        a = R.uniform(0, 2 * math.pi)
        e = R.uniform(-0.6, 1.4)
        d = Vector((math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e)))
        if d.z < -0.35 and d.y < 0.85:
            continue
        base = Vector((0, -0.04, 0.0)) + Vector((d.x * 0.1, d.y * 0.17, d.z * 0.09))
        tip = base + d * 0.08
        B.add(cyl(tuple(base), 0.022, 0.08, segs=5, r_top=0.0, axis=tuple(d)), mix(C["wood_dark"], C["metal_dark"], R.uniform(0, 0.5)))
    B.add(egg((0, 0.05, -0.08), (0.06, 0.05, 0.05), segs=12, rings=8), C["mole_belly"])
    B.add(ball((0, 0.06, -0.135), 0.022, segs=10, rings=7), C["black"])
    for s in (-1, 1):
        B.add(ball((s * 0.045, 0.11, -0.078), 0.017, segs=8, rings=6), C["black"])
        B.add(box((s * 0.045, 0.142, -0.085), (0.05, 0.01, 0.01), roll=s * 22), C["black"])
        B.add(ball((s * 0.07, 0.065, -0.07), 0.016, segs=6, rings=4), C["coral"])
    return finish(B, coll, ground=False)


def mallet(coll):
    """A soft toy mallet: the head along x (its faces at +-0.16), the handle up y, the grip round y 0.67 (WhackBooth.Grip:
    keep the two in step). The handle is long enough to show between the mitten and the head (2026-11-23)."""
    B = FastBuild("Godit_Mallet")
    L = 0.3
    B.add(cyl((-L / 2, 0, 0), 0.1, L, segs=18, axis=(1, 0, 0)), C["red"])
    for s in (-1, 1):
        B.add(cyl((s * (L / 2 - 0.042) - 0.023, 0, 0), 0.104, 0.046, segs=18, axis=(1, 0, 0)), C["cream"])
        B.add(disc((s * (L / 2 + 0.004), 0, 0), 0.09, (s, 0, 0), n=18, thick=0.012), C["coral"])
    B.add(cyl((0, 0.09, 0), 0.028, 0.53, segs=10), C["sun"])
    B.add(cyl((0, 0.6, 0), 0.037, 0.15, segs=10), C["grape"])
    B.add(ball((0, 0.77, 0), 0.04, segs=8, rings=6), C["grape"])
    return finish(B, coll, ground=False)


# ------------------------------------------------------------------------------------------------- Fruta!

def fruit_parts(kind):
    """A fruit's parts: (make, colour, glow), its middle at the origin; and its cut's colours (flesh, rind, section
    radii (y, z), seeds colour)."""
    p = []
    if kind == "Apple":
        r = 0.16
        p.append((egg((0, 0, 0), (r, r * 0.92, r), segs=18, rings=12), C["red"], 0.0))
        p.append((egg((-0.05, 0.05, -0.12), (0.06, 0.05, 0.03), segs=8, rings=6), tint("red", "white", 0.45), 0.0))
        p.append((tube([(0, r * 0.75, 0), (0.01, r * 1.15, 0.0), (0.03, r * 1.25, 0)], 0.012, segs=6, sub=2), C["wood_dark"], 0.0))
        p.append((egg((0.06, r * 1.12, 0), (0.055, 0.012, 0.028), segs=8, rings=5, rot=(0, 0, 20)), C["leaf"], 0.0))
        cut = ("#FFF1C4", C["red"], (r * 0.92, r), C["wood_deep"])
    elif kind == "Orange":
        r = 0.16
        p.append((egg((0, 0, 0), (r, r, r), segs=18, rings=12), C["orange"], 0.0))
        p.append((egg((-0.05, 0.05, -0.12), (0.05, 0.04, 0.03), segs=8, rings=6), tint("orange", "white", 0.45), 0.0))
        p.append((egg((0.03, r * 1.0, 0), (0.05, 0.012, 0.025), segs=8, rings=5, rot=(0, 0, 15)), C["leaf"], 0.0))
        cut = ("#FFB04A", "#FFE2A8", (r, r), None)
    elif kind == "Melon":
        r = 0.22

        def stripes(pt, n):
            q = Vector((-pt.x, pt.z, -pt.y))
            a = math.atan2(q.z, q.x)
            t = 0.5 + 0.5 * math.sin(a * 7 + q.y * 6.0)
            return mix(C["leaf_dark"], C["leaf"], 1.0 if t > 0.55 else 0.0)
        p.append((egg((0, 0, 0), (r * 1.15, r, r), segs=24, rings=14, rot=(0, 0, 0)), stripes, 0.0))
        p.append((egg((-0.06, 0.07, -0.17), (0.07, 0.05, 0.03), segs=8, rings=6), tint("leaf", "white", 0.4), 0.0))
        cut = (C["coral"], "#F4FFE0", (r, r), C["black"])
    elif kind == "Banana":
        pts = [(-0.17, 0.08, 0.0), (-0.09, -0.02, 0.0), (0.0, -0.05, 0.0), (0.09, -0.02, 0.0), (0.17, 0.08, 0.0)]
        p.append((tube(pts, [0.035, 0.058, 0.065, 0.058, 0.035], segs=10, sub=3, cap=True, start_cap=True), C["sun"], 0.0))
        p.append((tube([(0.17, 0.08, 0.0), (0.2, 0.12, 0.0)], 0.02, segs=6, sub=1), C["wood_dark"], 0.0))
        cut = ("#FFF6C8", C["sun"], (0.062, 0.062), None)
    elif kind == "Berry":
        r = 0.13
        p.append((egg((0, -0.01, 0), (r, r * 1.1, r), segs=16, rings=12), C["red"], 0.0))
        R = rng(2)
        for k in range(26):
            a = R.uniform(0, 2 * math.pi)
            e = R.uniform(-1.0, 0.7)
            d = Vector((math.sin(a) * math.cos(e), math.sin(e) * 1.1, math.cos(a) * math.cos(e)))
            p.append((ball(tuple(d * r * 1.0 + Vector((0, -0.01, 0))), 0.008, segs=5, rings=3), C["sun"], 0.0))
        for k in range(5):
            a = 2 * math.pi * k / 5
            p.append((egg((math.cos(a) * 0.05, r * 1.05, math.sin(a) * 0.05), (0.05, 0.012, 0.022), segs=8, rings=4,
                          rot=(0, 0, math.degrees(-a))), C["leaf"], 0.0))
        cut = ("#FF8A9A", C["red"], (r * 1.1, r), None)
    elif kind == "Pear":
        p.append((tube([(0, -0.12, 0), (0, -0.04, 0), (0, 0.06, 0), (0, 0.13, 0)], [0.13, 0.14, 0.085, 0.05], segs=16, sub=3,
                       cap=True, start_cap=True), tint("leaf", "sun", 0.55), 0.0))
        p.append((tube([(0, 0.15, 0), (0.02, 0.22, 0)], 0.012, segs=6, sub=1), C["wood_dark"], 0.0))
        cut = ("#FFF6D8", tint("leaf", "sun", 0.55), (0.14, 0.14), C["wood_deep"])
    elif kind == "Star":
        p.append((prism(star(0.17, 0.08), Vector((0, 0, -0.045)), (1, 0, 0), (0, 1, 0), 0.09, (0, 0, -1), back=True), C["gold"], 0.5))
        p.append((prism(star(0.1, 0.045), Vector((0, 0, -0.06)), (1, 0, 0), (0, 1, 0), 0.02, (0, 0, -1)), C["cream"], 0.8))
        cut = None
    else:   # the bomb
        p.append((egg((0, -0.01, 0), (0.15, 0.15, 0.15), segs=18, rings=12), C["black"], 0.0))
        p.append((egg((-0.05, 0.05, -0.12), (0.045, 0.035, 0.025), segs=8, rings=6), C["metal_dark"], 0.0))
        p.append((cyl((0, 0.12, 0), 0.05, 0.05, segs=12), C["metal"], 0.0))
        p.append((tube([(0, 0.17, 0), (0.03, 0.22, 0), (0.06, 0.24, 0)], 0.012, segs=6, sub=2), C["wood_light"], 0.0))
        cut = None
    return p, cut


FRUITS = ("Apple", "Orange", "Melon", "Banana", "Berry", "Pear", "Star", "Bomb")


def fruit(coll, kind):
    B = FastBuild(f"Fruta_{kind}")
    parts, _ = fruit_parts(kind)
    for make, colour, glow in parts:
        B.add(make, colour, glow=glow)
    return finish(B, coll, ground=False)


def fruit_half(coll, kind):
    """The +x half of a fruit, cut at x = 0: the skin's parts clipped, the cut face its flesh (a rind round it, seeds)."""
    parts, cut = fruit_parts(kind)
    if cut is None:
        return None
    flesh, rind, (ry, rz), seeds = cut
    B = FastBuild(f"Fruta_{kind}_Half")
    for make, colour, glow in parts:
        B.add(clip_x(make, keep_positive=True), colour, glow=glow)
    # the cut face: an ellipse facing -x, the rind round it, then the flesh (a little proud of it), seeds
    n = 28
    outline = [(math.cos(2 * math.pi * k / n) * rz * 0.98, math.sin(2 * math.pi * k / n) * ry * 0.98) for k in range(n)]
    B.add(prism(outline, Vector((0.004, 0, 0)), (0, 0, 1), (0, 1, 0), 0.006, (-1, 0, 0)), rind)
    inner = [(x * 0.86, y * 0.86) for x, y in outline]
    B.add(prism(inner, Vector((0.002, 0, 0)), (0, 0, 1), (0, 1, 0), 0.008, (-1, 0, 0)), flesh)
    if seeds:
        R = rng(len(kind))
        for k in range(7 if kind == "Melon" else 5):
            a = 2 * math.pi * k / (7 if kind == "Melon" else 5) + 0.3
            rr = 0.45 if kind == "Melon" else 0.25
            B.add(egg((-0.008, math.sin(a) * ry * rr, math.cos(a) * rz * rr), (0.004, 0.016, 0.01), segs=6, rings=4), seeds)
    return finish(B, coll, ground=False)


def splat(coll):
    B = FastBuild("Fruta_Splat")
    R = rng(8)
    pts = []
    n = 22
    for k in range(n):
        a = 2 * math.pi * k / n
        r = 0.2 * (1.0 + (0.45 if k % 3 == 0 else 0.0) + R.uniform(-0.08, 0.1))
        pts.append((math.cos(a) * r, math.sin(a) * r))
    B.add(prism(pts, Vector((0, 0, 0)), (1, 0, 0), (0, 1, 0), 0.004, (0, 0, -1)), C["white"])
    for k in range(6):
        a = R.uniform(0, 2 * math.pi)
        d = R.uniform(0.3, 0.42)
        B.add(disc((math.cos(a) * d, math.sin(a) * d, -0.002), R.uniform(0.02, 0.045), (0, 0, -1), n=10, thick=0.004), C["white"])
    return finish(B, coll, ground=False)


# ------------------------------------------------------------------------------------------------- Kap! and Zogu!

def candy(coll, i):
    colours = ("coral", "sky", "leaf", "grape")
    c = colours[i]
    B = FastBuild(f"Kap_Candy{i}")
    B.add(egg((0, 0, 0), (0.1, 0.075, 0.075), segs=16, rings=10), C[c])
    for k in (-1, 1):
        B.add(egg((k * 0.04, 0, -0.012), (0.012, 0.074, 0.06), segs=8, rings=6), C["white"])
    for s in (-1, 1):
        B.add(tube([(s * 0.09, 0, 0), (s * 0.13, 0, 0), (s * 0.18, 0, 0)], [0.03, 0.035, 0.075], segs=10, sub=2), tint(c, "white", 0.45))
    return finish(B, coll, ground=False)


def lollipop(coll):
    B = FastBuild("Kap_Lollipop")

    def swirl(p, n):
        q = Vector((-p.x, p.z, -p.y))
        a = math.atan2(q.y - 0.12, q.x)
        r = math.hypot(q.x, q.y - 0.12)
        t = (a / (2 * math.pi) + r * 9.0) % 1.0
        return col("pink") if t < 0.33 else col("white") if t < 0.5 else col("sky") if t < 0.83 else col("white")
    n = 40
    rings_ = 6

    def make(bm):
        import bmesh as bm_
        centre_f = bm.verts.new(U(0, 0.12, -0.03))
        centre_b = bm.verts.new(U(0, 0.12, 0.03))
        prev_f, prev_b = None, None
        rings_f, rings_b = [], []
        for j in range(1, rings_ + 1):
            rr = 0.11 * j / rings_
            rf = [bm.verts.new(U(math.cos(2 * math.pi * k / n) * rr, 0.12 + math.sin(2 * math.pi * k / n) * rr, -0.03 * (1 - (j / rings_) ** 4)))
                  for k in range(n)]
            rb = [bm.verts.new(U(math.cos(2 * math.pi * k / n) * rr, 0.12 + math.sin(2 * math.pi * k / n) * rr, 0.03 * (1 - (j / rings_) ** 4)))
                  for k in range(n)]
            rings_f.append(rf)
            rings_b.append(rb)
        faces = []
        for k in range(n):
            k2 = (k + 1) % n
            faces.append(bm.faces.new((centre_f, rings_f[0][k], rings_f[0][k2])))
            faces.append(bm.faces.new((centre_b, rings_b[0][k2], rings_b[0][k])))
            for j in range(rings_ - 1):
                faces.append(bm.faces.new((rings_f[j][k], rings_f[j + 1][k], rings_f[j + 1][k2], rings_f[j][k2])))
                faces.append(bm.faces.new((rings_b[j][k2], rings_b[j + 1][k2], rings_b[j + 1][k], rings_b[j][k])))
            faces.append(bm.faces.new((rings_f[-1][k], rings_b[-1][k], rings_b[-1][k2], rings_f[-1][k2])))
        bm_.ops.recalc_face_normals(bm, faces=faces)
    B.add(make, swirl)
    B.add(cyl((0, -0.16, 0), 0.012, 0.18, segs=8), C["white"])
    return finish(B, coll, ground=False)


def floss(coll):
    B = FastBuild("Kap_Floss")
    B.add(cyl((0, -0.16, 0), 0.012, 0.12, segs=10, r_top=0.045), C["cream"])
    for k, (c, r) in enumerate((((0, 0.03, 0), 0.1), ((0.06, 0.07, -0.01), 0.075), ((-0.06, 0.06, 0.01), 0.075), ((0, 0.12, 0), 0.07))):
        B.add(lump(c, (r, r * 0.9, r), seed=k + 3, amp=0.12, subdiv=2), C["pink_light"])
    return finish(B, coll, ground=False)


def gold_star(coll):
    B = FastBuild("Item_Star")
    B.add(prism(star(0.16, 0.075), Vector((0, 0, -0.04)), (1, 0, 0), (0, 1, 0), 0.08, (0, 0, -1), back=True), C["gold"], glow=0.55)
    B.add(prism(star(0.095, 0.045), Vector((0, 0, -0.055)), (1, 0, 0), (0, 1, 0), 0.02, (0, 0, -1)), C["cream"], glow=0.8)
    for s in (-1, 1):
        B.add(ball((s * 0.03, 0.01, -0.07), 0.012, segs=6, rings=4), C["black"])
    return finish(B, coll, ground=False)


def player_star(coll, name, colour, inner):
    """A player's own star in Zogu! for two: the gold star's shape in their colour."""
    B = FastBuild(name)
    B.add(prism(star(0.16, 0.075), Vector((0, 0, -0.04)), (1, 0, 0), (0, 1, 0), 0.08, (0, 0, -1), back=True), C[colour], glow=0.55)
    B.add(prism(star(0.095, 0.045), Vector((0, 0, -0.055)), (1, 0, 0), (0, 1, 0), 0.02, (0, 0, -1)), col(inner), glow=0.8)
    for s in (-1, 1):
        B.add(ball((s * 0.03, 0.01, -0.07), 0.012, segs=6, rings=4), C["black"])
    return finish(B, coll, ground=False)


def bomb(coll):
    B = FastBuild("Item_Bomb")
    parts, _ = fruit_parts("Bomb")
    for make, colour, glow in parts:
        B.add(make, colour, glow=glow)
    # a skull-ish white face so it reads as "don't"
    for s in (-1, 1):
        B.add(egg((s * 0.04, 0.01, -0.135), (0.025, 0.03, 0.012), segs=8, rings=6), C["white"])
    return finish(B, coll, ground=False)


def balloon(coll, i):
    colours = ("coral", "sky", "sun", "grape")
    c = colours[i]
    B = FastBuild(f"Item_Balloon{i}")
    B.add(egg((0, 0.0, 0), (0.15, 0.18, 0.15), segs=18, rings=12), C[c])
    B.add(egg((-0.05, 0.07, -0.11), (0.035, 0.05, 0.02), segs=8, rings=6), tint(c, "white", 0.65))
    B.add(cone_y((0, -0.2, 0), 0.03, 0.035, segs=8, r_top=0.008), shade(c, 0.8))
    pts = [(0.0, -0.2, 0.0), (0.02, -0.3, 0.0), (-0.015, -0.42, 0.0), (0.01, -0.55, 0.0)]
    B.add(tube(pts, 0.004, segs=4, sub=3, cap=False), C["white"])
    return finish(B, coll, ground=False)


def basket(coll):
    B = FastBuild("Kap_Basket")
    rows = 6
    for j in range(rows):
        y0 = -0.24 + 0.24 * j / rows
        r0 = 0.24 + 0.06 * j / rows
        r1 = 0.24 + 0.06 * (j + 1) / rows
        B.add(cyl((0, y0, 0), r0, 0.24 / rows + 0.002, segs=22, r_top=r1, caps=j == 0),
              C["wood_light"] if j % 2 == 0 else C["wood"])
    B.add(torus((0, 0.0, 0), 0.3, 0.03, axis="y", segs=8, n=26), C["wood_dark"])
    # a red ribbon and bow in front
    B.add(torus((0, -0.12, 0), 0.272, 0.012, axis="y", segs=5, n=26), C["coral"])
    for s in (-1, 1):
        B.add(egg((s * 0.05, -0.1, -0.29), (0.05, 0.035, 0.02), segs=8, rings=6), C["coral"])
    B.add(ball((0, -0.1, -0.29), 0.022, segs=8, rings=6), C["red"])
    # the strap over the shoulders (worn like a vendor's tray)
    B.add(tube([(-0.26, 0.0, 0.05), (-0.18, 0.32, 0.12), (0.0, 0.45, 0.16), (0.18, 0.32, 0.12), (0.26, 0.0, 0.05)], 0.018, segs=6,
               sub=3, cap=False), C["coral"])
    return finish(B, coll, ground=False)


def candy_cloud(coll):
    B = FastBuild("Kap_Cloud")
    balls = [((0, 0, 0), 0.5), ((0.55, -0.08, 0.05), 0.4), ((-0.55, -0.06, 0.02), 0.42), ((0.25, 0.25, 0.1), 0.38),
             ((-0.28, 0.22, 0.08), 0.36), ((1.0, -0.15, 0.1), 0.3), ((-1.0, -0.12, 0.08), 0.3)]
    for k, (c, r) in enumerate(balls):
        B.add(lump(c, (r * 1.1, r * 0.85, r * 0.8), seed=k + 11, amp=0.06, subdiv=3, flat_bottom=-0.25),
              lambda p, n: mix(C["pink_light"], C["pink"], max(0.0, min(1.0, (0.1 - p.z) / 0.4))), sphere=(U(0, 0, 0), 0.6))
    return finish(B, coll, ground=False)


def bird(coll, i, colour):
    B = FastBuild(f"Zogu_Bird{i}")
    B.add(egg((0, 0, 0), (0.26, 0.23, 0.22), segs=18, rings=12), C[colour])
    B.add(egg((0.05, -0.06, 0.0), (0.18, 0.15, 0.17), segs=14, rings=10), C["cream"])
    # facing +x (the way it flies): the beak, eyes, cheeks, a tuft, a tail
    B.add(cyl((0.22, 0.01, 0), 0.06, 0.13, segs=10, r_top=0.0, axis=(1, -0.1, 0)), C["orange"])
    for s in (-1, 1):
        B.add(ball((0.17, 0.08, s * 0.13), 0.04, segs=10, rings=7), C["black"])
        B.add(ball((0.2, 0.095, s * 0.145), 0.012, segs=6, rings=4), C["white"])
        B.add(ball((0.18, -0.01, s * 0.15), 0.03, segs=8, rings=5), C["pink"])
    for k in (-1, 0, 1):
        B.add(egg((0.05 + k * 0.035, 0.25, 0), (0.022, 0.07, 0.02), segs=8, rings=5, rot=(0, k * 30 - 10, 0)), shade(colour, 0.8))
    for k in (-1, 0, 1):
        B.add(egg((-0.27, 0.05 + k * 0.03, k * 0.03), (0.08, 0.025, 0.04), segs=8, rings=5, rot=(0, -15 + k * 12, 0)),
              shade(colour, 0.8))
    for s in (-1, 1):
        B.add(tube([(0.02, -0.2, s * 0.06), (0.03, -0.26, s * 0.06)], 0.012, segs=6, sub=1), C["orange"])
    body = finish(B, coll, ground=False)
    wings = []
    for side, tag in ((1, "L"), (-1, "R")):
        W = FastBuild(f"Zogu_Wing{i}{tag}")
        # pivot at the shoulder; the wing spreads out to -z for the near (left) wing seen from the camera at -z
        W.add(egg((-0.02, 0.0, -side * 0.14), (0.14, 0.035, 0.15), segs=12, rings=8, rot=(0, 0, 0)), shade(colour, 0.88))
        for k in range(3):
            W.add(egg((-0.08 + k * 0.05, 0.0, -side * (0.24 + k * 0.01)), (0.035, 0.025, 0.08), segs=8, rings=5), shade(colour, 0.75))
        wings.append(finish(W, coll, ground=False))
    return [body] + wings


def ring_item(coll):
    B = FastBuild("Zogu_Ring")
    B.add(torus((0, 0, 0), 0.62, 0.07, axis="z", segs=10, n=40), C["gold"], glow=0.25)
    n = 16
    for k in range(n):
        a = 2 * math.pi * k / n
        bulb(B, (math.cos(a) * 0.62, math.sin(a) * 0.62, -0.075), 0.04, group=(k % 3) + 1)
    return finish(B, coll, ground=False)


POLE_R = 0.24          # FlapRules.PoleHalf (0.03) x the sky's 8 m
POLE_LEN = 14.0
HOTAIR_RX, HOTAIR_RY = 0.88, 1.12     # FlapRules.EnvelopeRx, EnvelopeRy x 8 m
BASKET_BOTTOM, BASKET_HALF = 2.08, 0.28


def pole(coll):
    """Zogu!'s pole: a candy-striped tent pole rising out of the fair below, a gold knob and a lamp at its head, a pennant
    flying from it; pivot at its top (where the rules' top is), the stripes every half metre down 14 m."""
    B = FastBuild("Zogu_Pole")
    n = int(POLE_LEN / 0.5)
    for k in range(n):
        y1 = -0.06 - k * 0.5
        B.add(cyl((0, y1 - 0.5, 0), POLE_R, 0.502, segs=14, caps=False), C["red"] if k % 2 == 0 else C["cream"])
    B.add(cyl((0, -0.1, 0), POLE_R + 0.04, 0.1, segs=14), C["gold_dark"])
    B.add(ball((0, 0.1, 0), 0.19, segs=14, rings=10), C["gold"], glow=0.15)
    bulb(B, (0, 0.1, -0.17), 0.07, group=0, colour="bulb_warm", segs=8, rings=6)
    # the pennant: a long swallow-tailed flag on a little spar, flying back the way the bird came (-x)
    B.add(cyl((0, -0.42, 0), 0.025, 0.36, segs=6), C["iron"])
    flag = [(0.0, 0.0), (-0.62, 0.05), (-0.5, -0.13), (-0.66, -0.3), (0.0, -0.26)]
    B.add(prism(flag, Vector((-POLE_R + 0.02, -0.1, 0.0)), (1, 0, 0), (0, 1, 0), 0.03, (0, 0, -1), back=True), C["sun"])
    # rings of bulbs down the pole every 1.5 m, so it reads at night
    for k in range(1, 8):
        y = -0.06 - k * 1.5
        for j in range(8):
            a = 2 * math.pi * j / 8
            bulb(B, (math.cos(a) * (POLE_R + 0.01), y, math.sin(a) * (POLE_R + 0.01)), 0.045, group=(j + k) % 3 + 1,
                 colour=("bulb", "bulb_pink", "bulb_blue")[k % 3], segs=5, rings=3)
    return finish(B, coll, ground=False)


def envelope(c, rx, ry, colours, n_gores=12, rings=16, cols=3):
    """A hot-air balloon's envelope (Unity): a teardrop round the vertical axis through c, rx its widest radius, ry its
    half height, made of separate gores (each with its own vertices: the stripes stay crisp), coloured by turns."""
    def profile(t):
        # t 0 = the mouth at the bottom .. 1 = the crown; (height, radius as a share of rx)
        phi = -1.05 + t * (math.pi / 2 + 1.05 - 0.12)
        y = math.sin(phi) * ry
        r = math.cos(phi) ** 0.85 * (0.55 + 0.45 * min(1.0, (math.sin(phi) + 1.0) / 1.35))
        return y, max(0.05, r)

    def make(bm):
        for g in range(n_gores):
            a0 = 2 * math.pi * g / n_gores + 0.004
            a1 = 2 * math.pi * (g + 1) / n_gores - 0.004
            grid_ = []
            for j in range(rings + 1):
                y, r = profile(j / rings)
                row = []
                for i in range(cols + 1):
                    a = a0 + (a1 - a0) * i / cols
                    # the gore bulges a little between its seams
                    bulge = 1.0 + 0.035 * math.sin(math.pi * i / cols)
                    row.append(bm.verts.new(U(c[0] + math.cos(a) * r * rx * bulge, c[1] + y, c[2] + math.sin(a) * r * rx * bulge)))
                grid_.append(row)
            faces = []
            for j in range(rings):
                for i in range(cols):
                    faces.append(bm.faces.new((grid_[j][i], grid_[j][i + 1], grid_[j + 1][i + 1], grid_[j + 1][i])))
            cb = U(*c)
            for f in faces:
                f.normal_update()
                mid = f.calc_center_median()
                # outward from the balloon's vertical axis (Blender's z is Unity's y)
                if f.normal.dot(mid - Vector((cb.x, cb.y, mid.z))) < 0:
                    f.normal_flip()

    def colour(p, n):
        q = Vector((-p.x, p.z, -p.y))
        a = math.atan2(q.z - c[2], q.x - c[0]) % (2 * math.pi)
        g = int(a / (2 * math.pi / n_gores)) % len(colours)
        return col(colours[g])
    return make, colour


def hot_air(coll, i):
    """Zogu!'s hot-air balloon: a striped envelope with a crown band, the mouth's skirt, a burner, ropes down to a wicker
    basket; pivot in the envelope's middle (the rules' Y)."""
    palettes = (("coral", "cream"), ("sky", "sun"), ("grape", "mint"))
    a, b = palettes[i % 3]
    B = FastBuild(f"Zogu_HotAir{i}")
    make, colour = envelope((0, 0, 0), HOTAIR_RX, HOTAIR_RY, (a, b))
    B.add(make, colour)
    # a band round the widest part, a crown on top
    B.add(torus((0, 0.18, 0), HOTAIR_RX * 0.99, 0.035, axis="y", segs=6, n=36), C["gold"])
    B.add(ball((0, HOTAIR_RY * 0.97, 0), 0.16, segs=12, rings=6, squash=0.5), shade(a, 0.85))
    # the mouth: a darker skirt, the burner's glow inside it
    mouth_y = -HOTAIR_RY * 0.87
    B.add(cyl((0, mouth_y - 0.22, 0), 0.26, 0.24, segs=16, r_top=0.33, caps=False), shade(b, 0.7))
    B.add(cyl((0, mouth_y - 0.5, 0), 0.09, 0.16, segs=10), C["metal_dark"])
    B.add(ball((0, mouth_y - 0.34, 0), 0.08, segs=8, rings=6), col("bulb_warm"), glow=1.0)
    # the ropes and the basket
    top_b, bot_b = -BASKET_BOTTOM + 0.42, -BASKET_BOTTOM
    for sx in (-1, 1):
        for sz in (-1, 1):
            B.add(tube([(sx * 0.24, mouth_y - 0.18, sz * 0.24), (sx * BASKET_HALF * 0.92, top_b + 0.04, sz * BASKET_HALF * 0.92)],
                       0.014, segs=4, sub=1, cap=False), C["wood_dark"])
    B.add(box((0, (top_b + bot_b) / 2, 0), (BASKET_HALF * 2, top_b - bot_b, BASKET_HALF * 2), bevel=0.03), C["wood"])
    for k in range(3):
        y = bot_b + 0.08 + k * 0.13
        B.add(box((0, y, -BASKET_HALF - 0.004), (BASKET_HALF * 2 - 0.04, 0.035, 0.012)), C["wood_dark"])
    B.add(box((0, top_b, 0), (BASKET_HALF * 2 + 0.06, 0.06, BASKET_HALF * 2 + 0.06), bevel=0.02), C["wood_light"])
    # a little flag on the basket's corner
    B.add(cyl((BASKET_HALF - 0.03, top_b, -BASKET_HALF + 0.03), 0.012, 0.32, segs=5), C["iron"])
    B.add(prism([(0, 0), (0.2, -0.05), (0, -0.12)], Vector((BASKET_HALF - 0.02, top_b + 0.31, -BASKET_HALF + 0.03)), (1, 0, 0), (0, 1, 0), 0.02,
                (0, 0, -1), back=True), C[a])
    return finish(B, coll, ground=False)


def zogu_strips(coll):
    """The flight's scenery, three strips tiled along x every ZOGU_TILE metres (the game repeats them): Zogu_Clouds
    (soft clouds round the bird's height, in front), Zogu_Fair (the fair seen from the sky: tents, a little wheel,
    trees, lamp posts, string lights), Zogu_Hills (hills and the town far behind)."""
    T = ZOGU_TILE
    out = []
    R = rng(17)
    B = FastBuild("Zogu_Clouds")
    for k in range(6):
        x = (k + 0.5) * T / 6 + R.uniform(-1.5, 1.5)
        y = R.uniform(9.0, 15.0)
        z = R.uniform(30.0, 45.0)
        s = R.uniform(1.6, 2.6)
        for j in range(4):
            B.add(lump((x + (j - 1.5) * 0.7 * s, y + (0.25 if j in (1, 2) else 0.0) * s, z), (0.7 * s, 0.45 * s, 0.5 * s), seed=k * 5 + j,
                       amp=0.07, subdiv=2, flat_bottom=y - 0.25 * s),
                  lambda p, n: mix("#9A8AD8", "#E8E0FF", max(0.0, min(1.0, (p.z - 1.0) / 8.0))), sphere=(U(x, y, z), 0.5))
    out.append(finish(B, coll, ground=False))
    B = FastBuild("Zogu_Fair")
    B.add(box((T / 2, -6.2, 20.0), (T + 0.4, 0.4, 24.0)), C["grass_dark"])
    for k in range(4):
        x = (k + 0.3) * T / 4 + R.uniform(-1, 1)
        z = R.uniform(14.0, 24.0)
        r = R.uniform(2.2, 3.4)
        for j in range(12):
            a0, a1 = 2 * math.pi * j / 12, 2 * math.pi * (j + 1) / 12
            colour = C["red"] if (j + k) % 2 == 0 else C["cream"]
            B.add(slab([(x, -6.0 + r * 1.6, z), (x + math.cos(a1) * r, -6.0 + r * 0.6, z + math.sin(a1) * r),
                        (x + math.cos(a0) * r, -6.0 + r * 0.6, z + math.sin(a0) * r), (x, -6.0 + r * 1.6, z)], 0.04), colour)
            B.add(slab([(x + math.cos(a0) * r, -6.0, z + math.sin(a0) * r), (x + math.cos(a1) * r, -6.0, z + math.sin(a1) * r),
                        (x + math.cos(a1) * r, -6.0 + r * 0.6, z + math.sin(a1) * r),
                        (x + math.cos(a0) * r, -6.0 + r * 0.6, z + math.sin(a0) * r)], 0.04), colour)
            bulb(B, (x + math.cos(a0) * (r + 0.05), -6.0 + r * 0.6, z + math.sin(a0) * (r + 0.05)), 0.1, group=(j % 3) + 1)
    for k in range(9):
        x = (k + 0.5) * T / 9
        z = R.uniform(10.0, 28.0)
        s = R.uniform(0.9, 1.5)
        B.add(tube([(x, -6.0, z), (x, -6.0 + 1.6 * s, z)], 0.15 * s, segs=6, sub=1), C["wood_deep"])
        B.add(lump((x, -6.0 + 2.6 * s, z), (1.1 * s, 1.0 * s, 1.1 * s), seed=k + 30, amp=0.08, subdiv=2), C["grass"],
              sphere=(U(x, -6.0 + 2.6 * s, z), 0.6))
    # a little ferris wheel in the middle of the tile
    wx, wy, wz, wr = T * 0.62, 0.5, 30.0, 6.0
    B.add(torus((wx, wy, wz), wr, 0.09, axis="z", segs=6, n=32), C["metal"])
    for j in range(12):
        a = 2 * math.pi * j / 12
        B.add(tube([(wx, wy, wz), (wx + math.cos(a) * wr, wy + math.sin(a) * wr, wz)], 0.04, segs=4, sub=1, cap=False), C["metal"])
        bulb(B, (wx + math.cos(a) * wr, wy + math.sin(a) * wr, wz - 0.1), 0.14, group=(j % 3) + 1,
             colour=("bulb", "bulb_pink", "bulb_blue")[j % 3])
    for s in (-1, 1):
        B.add(tube([(wx, wy, wz + 0.3), (wx + s * 3.5, -6.0, wz + 0.8)], 0.12, segs=6, sub=1), C["metal"])
    # string lights across the tile
    for k in range(3):
        x0, x1 = k * T / 3, (k + 1) * T / 3
        pts = [(x0 + (x1 - x0) * t, -1.5 - 1.2 * 4 * t * (1 - t), 8.0) for t in (q / 12 for q in range(13))]
        B.add(tube(pts, 0.025, segs=4, sub=1, cap=False), C["iron"])
        bulbs_along(B, [(p[0], p[1] - 0.1, p[2]) for p in pts], 0.9, r=0.09, colours=("bulb", "bulb_pink", "bulb_blue"))
        B.add(cyl((x0, -6.0, 8.0), 0.1, 4.6, segs=6), C["iron"])
    out.append(finish(B, coll, ground=False))
    B = FastBuild("Zogu_Hills")
    pts_top = []
    for k in range(41):
        x = T * 3 * k / 40
        pts_top.append((x, -4.0 + 9.0 * (0.5 + 0.3 * math.sin(2 * math.pi * x / (T * 3)) + 0.2 * math.sin(2 * math.pi * x * 3 / (T * 3)))))

    def hills(bm):
        vt = [bm.verts.new(U(x, y, 90.0)) for x, y in pts_top]
        vb = [bm.verts.new(U(x, -20.0, 90.0)) for x, _ in pts_top]
        faces = [bm.faces.new((vb[k], vb[k + 1], vt[k + 1], vt[k])) for k in range(len(vt) - 1)]
        for f in faces:
            f.normal_update()
            if f.normal.dot(U(0, 0, -1) - U(0, 0, 0)) < 0:
                f.normal_flip()
    B.add(hills, C["hill"])
    for k in range(18):
        x = R.uniform(0, T * 3)
        y = -4.0 + R.uniform(0.0, 5.0)
        B.add(box((x, y, 88.0), (1.6, 1.4, 0.4)), C["night"])
        B.add(box((x, y + 0.1, 87.7), (0.4, 0.4, 0.05)), col("bulb_warm"), glow=1.0)
    out.append(finish(B, coll, ground=False))
    return out


# ------------------------------------------------------------------------------------------------- Koshi!

def koshi_machine(coll):
    B = FastBuild("Koshi_Machine")
    w = 1.3
    # the front cabinet with the ball trough (balls roll down to the player)
    B.add(rbox((0, 0.42, 0.3), (w, 0.84, 0.6), power=7.0), C["orange"])
    B.add(rbox((0, 0.42, -0.005), (w - 0.2, 0.6, 0.02), power=8.0), C["cream"])
    B.add(rbox((0, 0.42, -0.02), (w - 0.34, 0.46, 0.02), power=8.0), tint("orange", "white", 0.3))
    B.add(box((0, 0.86, 0.3), (w + 0.04, 0.05, 0.64)), C["gold"])
    B.add(slab([(-0.5, 0.9, 0.05), (0.5, 0.9, 0.05), (0.5, 0.95, 0.55), (-0.5, 0.95, 0.55)], 0.03), C["night"])
    for k in range(3):
        B.add(ball((-0.25 + k * 0.25, 0.99, 0.12 + k * 0.12), 0.1, segs=14, rings=10), C["orange"])
    # the lane: rising to the back, side frames with nets (bars), the backboard's tower
    B.add(slab([(-w / 2 + 0.06, 0.95, 0.6), (w / 2 - 0.06, 0.95, 0.6), (w / 2 - 0.06, 1.2, KOSHI_BACK), (-w / 2 + 0.06, 1.2, KOSHI_BACK)],
               0.05), tint("orange", "wood_light", 0.6))
    for s in (-1, 1):
        x = s * (w / 2 - 0.03)
        B.add(tube([(x, 0.86, 0.02), (x, 1.75, 0.6), (x, 2.2, KOSHI_BACK)], 0.03, segs=6, sub=2, cap=False), C["metal"])
        B.add(tube([(x, 0.95, 0.6), (x, 1.2, KOSHI_BACK)], 0.03, segs=6, sub=1, cap=False), C["metal"])
        for k in range(9):
            z = 0.6 + (KOSHI_BACK - 0.6) * k / 8
            y0 = 0.95 + 0.25 * (z - 0.6) / (KOSHI_BACK - 0.6)
            y1 = 1.75 + 0.45 * (z - 0.6) / (KOSHI_BACK - 0.6)
            B.add(tube([(x, y0, z), (x, y1, z)], 0.008, segs=4, sub=1, cap=False), C["cream"])
        B.add(cyl((s * (w / 2 - 0.05), 0.0, KOSHI_BACK + 0.15), 0.06, 3.3, segs=10), C["metal_dark"])
    # the backboard's frame and the top: a score panel with chasing bulbs
    B.add(rbox((0, 2.15, KOSHI_BACK + 0.3), (w, 1.6, 0.12), power=8.0), C["navy"])
    B.add(rbox((0, 3.15, KOSHI_BACK + 0.15), (w + 0.1, 0.55, 0.3), power=6.0), C["orange_dark"])
    B.add(rbox((0, 3.15, KOSHI_BACK - 0.005), (w - 0.3, 0.34, 0.04), power=8.0), C["night"])
    for k in range(4):
        B.add(box((-0.33 + k * 0.22, 3.15, KOSHI_BACK - 0.03), (0.16, 0.24, 0.01)), C["ink"], glow=0.3)
    zf = KOSHI_BACK - 0.01
    bulbs_along(B, [(-w / 2 - 0.02, 2.9, zf), (w / 2 + 0.02, 2.9, zf), (w / 2 + 0.02, 3.4, zf), (-w / 2 - 0.02, 3.4, zf),
                    (-w / 2 - 0.02, 2.9, zf)], 0.12, r=0.03)
    # the slot the hoop slides along
    B.add(box((0, RIM_Y + 0.32, KOSHI_BACK + 0.2), (w - 0.1, 0.06, 0.06)), C["metal_dark"])
    return finish(B, coll)


def koshi_hoop(coll):
    B = FastBuild("Koshi_Hoop")
    # the backboard behind the rim: white with an orange square, a gold frame
    B.add(rbox((0, 0.3, 0.32), (0.92, 0.62, 0.04), power=10.0), C["white"])
    B.add(rbox((0, 0.3, 0.34), (0.98, 0.68, 0.03), power=10.0), C["gold_dark"])
    for (x, y, sx, sy) in ((0, 0.09, 0.4, 0.03), (0, 0.39, 0.4, 0.03), (-0.185, 0.24, 0.03, 0.3), (0.185, 0.24, 0.03, 0.3)):
        B.add(box((x, y, 0.295), (sx, sy, 0.01)), C["orange"])
    # the rim, its bracket, the net
    B.add(torus((0, 0, 0), 0.19, 0.014, axis="y", segs=6, n=28), C["orange"])
    B.add(box((0, -0.01, 0.25), (0.1, 0.05, 0.12)), C["orange_dark"])
    n = 12
    top = ring_pts((0, -0.005, 0), 0.185, n, axis="y")
    mid = ring_pts((0, -0.17, 0), 0.15, n, axis="y")
    bot = ring_pts((0, -0.33, 0), 0.11, n, axis="y")
    for k in range(n):
        k2 = (k + 1) % n
        B.add(tube([top[k], mid[k2], bot[k]], 0.005, segs=3, sub=1, cap=False), C["white"])
        B.add(tube([top[k2], mid[k], bot[k2]], 0.005, segs=3, sub=1, cap=False), C["white"])
    B.add(tube(ring_pts((0, -0.17, 0), 0.15, 16, axis="y"), 0.005, segs=3, sub=1, cap=False), C["white"])
    B.add(tube(ring_pts((0, -0.33, 0), 0.11, 16, axis="y"), 0.005, segs=3, sub=1, cap=False), C["white"])
    return finish(B, coll, ground=False)


def basketball(coll):
    B = FastBuild("Koshi_Ball")
    r = 0.11
    B.add(ball((0, 0, 0), r, segs=18, rings=12), C["orange"])
    for axis in ("z", "x"):
        B.add(torus((0, 0, 0), r + 0.002, 0.005, axis=axis, segs=4, n=28), C["black"])
    for s in (-1, 1):
        seam = []
        for k in range(29):
            a = 2 * math.pi * k / 28
            yy, zz = math.cos(a) * r * 0.66, math.sin(a) * r * 0.66
            xx = s * math.sqrt(max(0.0, (r + 0.002) ** 2 - yy * yy - zz * zz))
            seam.append((xx, yy, zz))
        B.add(tube(seam, 0.005, segs=4, sub=1, cap=False), C["black"])
    return finish(B, coll, ground=False)


# ------------------------------------------------------------------------------------------------- Muri!

def muri_frame(coll):
    out = []
    B = FastBuild("Muri_Post")
    B.add(rbox((0, 1.45, 0), (0.24, 2.9, 0.3), power=6.0), C["grape_dark"])
    B.add(rbox((0, 1.45, -0.13), (0.14, 2.7, 0.06), power=8.0), C["sun"])
    bulbs_along(B, [(0, 0.15, -0.17), (0, 2.75, -0.17)], 0.2, r=0.035)
    out.append(finish(B, coll, ground=False))
    for width, tag in ((3.8, "38"), (4.2, "42")):
        B = FastBuild(f"Muri_Beam{tag}")
        B.add(rbox((0, 0, 0), (width + 0.24, 0.26, 0.3), power=6.0), C["grape_dark"])
        B.add(rbox((0, 0, -0.13), (width, 0.14, 0.06), power=8.0), C["sun"])
        bulbs_along(B, [(-width / 2, 0, -0.17), (width / 2, 0, -0.17)], 0.2, r=0.035)
        out.append(finish(B, coll, ground=False))
    return out


# ------------------------------------------------------------------------------------------------- the plush prizes

def plush(coll, i):
    B = FastBuild(f"Plush_{i}")
    s = 1.0
    if i == 0:      # a dinosaur
        g, b = C["leaf"], C["mint"]
        B.add(egg((0, 0.2, 0), (0.17, 0.2, 0.15), segs=16, rings=10), g)
        B.add(egg((0, 0.18, -0.1), (0.11, 0.14, 0.06), segs=12, rings=8), b)
        B.add(egg((0, 0.47, -0.03), (0.14, 0.13, 0.15), segs=16, rings=10), g)
        B.add(egg((0, 0.43, -0.15), (0.1, 0.07, 0.07), segs=12, rings=8), g)
        for k in range(4):
            B.add(cone_y((0, 0.58 - k * 0.12, 0.1 + k * 0.03), 0.04, 0.07, segs=6), C["sun"])
        B.add(tube([(0, 0.12, 0.12), (0, 0.08, 0.25), (0, 0.05, 0.33)], [0.07, 0.05, 0.02], segs=8, sub=2), g)
        eye_y, eye_z, gap = 0.51, -0.13, 0.06
    elif i == 1:    # a teddy
        f, b = C["wood_light"], C["cream"]
        B.add(egg((0, 0.18, 0), (0.17, 0.19, 0.14), segs=16, rings=10), f)
        B.add(egg((0, 0.17, -0.1), (0.1, 0.12, 0.05), segs=12, rings=8), b)
        B.add(ball((0, 0.44, -0.01), 0.15, segs=16, rings=10), f)
        for sx in (-1, 1):
            B.add(ball((sx * 0.11, 0.56, 0.0), 0.055, segs=10, rings=7), f)
            B.add(ball((sx * 0.11, 0.56, -0.025), 0.03, segs=8, rings=6), C["pink_light"])
        B.add(egg((0, 0.4, -0.13), (0.06, 0.045, 0.04), segs=10, rings=7), b)
        B.add(ball((0, 0.42, -0.165), 0.02, segs=8, rings=6), C["black"])
        eye_y, eye_z, gap = 0.47, -0.13, 0.055
    elif i == 2:    # a bunny
        f, b = C["white"], C["pink_light"]
        B.add(egg((0, 0.18, 0), (0.15, 0.18, 0.13), segs=16, rings=10), f)
        B.add(ball((0, 0.42, -0.01), 0.14, segs=16, rings=10), f)
        for sx in (-1, 1):
            B.add(egg((sx * 0.06, 0.64, 0.0), (0.04, 0.13, 0.025), segs=10, rings=8, rot=(0, sx * 12, 0)), f)
            B.add(egg((sx * 0.06, 0.64, -0.015), (0.022, 0.1, 0.012), segs=8, rings=6, rot=(0, sx * 12, 0)), b)
        B.add(ball((0, 0.4, -0.14), 0.018, segs=8, rings=6), C["pink"])
        B.add(ball((0, 0.12, 0.13), 0.05, segs=10, rings=7), f)
        eye_y, eye_z, gap = 0.45, -0.12, 0.055
    elif i == 3:    # a kitten
        f, b = C["orange"], C["cream"]
        B.add(egg((0, 0.18, 0), (0.15, 0.18, 0.13), segs=16, rings=10), f)
        B.add(egg((0, 0.17, -0.09), (0.09, 0.11, 0.05), segs=12, rings=8), b)
        B.add(ball((0, 0.43, -0.01), 0.15, segs=16, rings=10), f)
        for sx in (-1, 1):
            B.add(cone_y((sx * 0.09, 0.53, 0.0), 0.05, 0.09, segs=6), f)
            for k in (-1, 1):
                B.add(box((sx * 0.13, 0.4 + k * 0.015, -0.12), (0.08, 0.004, 0.004), roll=sx * k * 8), C["black"])
        B.add(ball((0, 0.41, -0.15), 0.015, segs=8, rings=6), C["pink"])
        B.add(tube([(0.1, 0.06, 0.1), (0.2, 0.15, 0.15), (0.18, 0.32, 0.18)], [0.035, 0.03, 0.025], segs=8, sub=3), f)
        eye_y, eye_z, gap = 0.46, -0.13, 0.055
    elif i == 4:    # a unicorn
        f = C["white"]
        B.add(egg((0, 0.18, 0), (0.15, 0.18, 0.13), segs=16, rings=10), f)
        B.add(ball((0, 0.43, -0.01), 0.14, segs=16, rings=10), f)
        B.add(egg((0, 0.38, -0.12), (0.08, 0.06, 0.06), segs=12, rings=8), C["pink_light"])
        B.add(cyl((0, 0.53, -0.05), 0.035, 0.16, segs=8, r_top=0.0, axis=(0, 1, -0.25)), C["gold"], glow=0.3)
        for k, c in enumerate(("coral", "sun", "leaf", "sky", "grape")):
            B.add(ball((0.0, 0.56 - k * 0.07, 0.11 + k * 0.01), 0.045, segs=8, rings=6), C[c])
        eye_y, eye_z, gap = 0.46, -0.12, 0.06
    elif i == 5:    # an octopus
        f = C["grape"]
        B.add(egg((0, 0.32, 0), (0.17, 0.2, 0.16), segs=16, rings=12), f)
        for k in range(8):
            a = 2 * math.pi * k / 8
            B.add(tube([(math.cos(a) * 0.1, 0.18, math.sin(a) * 0.1), (math.cos(a) * 0.2, 0.06, math.sin(a) * 0.2),
                        (math.cos(a) * 0.27, 0.04, math.sin(a) * 0.27)], [0.045, 0.035, 0.02], segs=8, sub=2), f)
        for sx in (-1, 1):
            B.add(ball((sx * 0.07, 0.28, -0.14), 0.022, segs=6, rings=4), C["pink"])
        eye_y, eye_z, gap = 0.35, -0.145, 0.06
    elif i == 6:    # a panda
        f, k_ = C["white"], C["black"]
        B.add(egg((0, 0.18, 0), (0.17, 0.19, 0.14), segs=16, rings=10), k_)
        B.add(egg((0, 0.2, -0.08), (0.13, 0.14, 0.07), segs=12, rings=8), f)
        B.add(ball((0, 0.44, -0.01), 0.15, segs=16, rings=10), f)
        for sx in (-1, 1):
            B.add(ball((sx * 0.11, 0.56, 0.0), 0.05, segs=10, rings=7), k_)
            B.add(egg((sx * 0.055, 0.46, -0.115), (0.04, 0.05, 0.025), segs=8, rings=6, rot=(0, -sx * 20, 0)), k_)
        B.add(ball((0, 0.41, -0.15), 0.02, segs=8, rings=6), k_)
        eye_y, eye_z, gap = 0.47, -0.14, 0.055
    else:           # a duck
        f = C["sun"]
        B.add(egg((0, 0.18, 0), (0.17, 0.17, 0.16), segs=16, rings=10), f)
        B.add(ball((0, 0.42, -0.02), 0.14, segs=16, rings=10), f)
        B.add(egg((0, 0.39, -0.16), (0.07, 0.03, 0.06), segs=10, rings=6), C["orange"])
        for sx in (-1, 1):
            B.add(egg((sx * 0.16, 0.2, 0.02), (0.04, 0.09, 0.11), segs=10, rings=7, rot=(0, sx * 15, 0)), C["sun_dark"])
        B.add(egg((0, 0.56, 0.0), (0.02, 0.05, 0.02), segs=6, rings=4), C["sun_dark"])
        eye_y, eye_z, gap = 0.46, -0.12, 0.06
    for sx in (-1, 1):
        B.add(ball((sx * gap, eye_y, eye_z), 0.022, segs=8, rings=6), C["black"])
        B.add(ball((sx * gap + 0.008, eye_y + 0.01, eye_z - 0.015), 0.007, segs=6, rings=4), C["white"])
        if i not in (5,):
            B.add(ball((sx * (gap + 0.04), eye_y - 0.05, eye_z + 0.01), 0.02, segs=6, rings=4), C["pink"])
    if i in (0, 1, 3, 6):
        for sx in (-1, 1):
            B.add(egg((sx * 0.13, 0.06, -0.06), (0.06, 0.05, 0.08), segs=10, rings=7), B.vinfo[0][0])
    return finish(B, coll)


# ------------------------------------------------------------------------------------------------- all

def build():
    coll = clear(COLL)
    made = [cabinet(coll, "Godit_Cabinet", HOLES, 1.92), cabinet(coll, "Godit_CabinetSmall", HOLES_SMALL, 1.58)]
    made += [mole(coll, "Godit_Mole", C["skin_mole"], C["mole_belly"], C["sun"]),
             mole(coll, "Godit_MoleDizzy", C["skin_mole"], C["mole_belly"], C["sun"], dizzy=True),
             mole(coll, "Godit_MoleGold", C["gold"], C["cream"], C["gold"], crown=True, sparkle=True),
             mole(coll, "Godit_MoleGoldDizzy", C["gold"], C["cream"], C["gold"], dizzy=True, crown=True, sparkle=True),
             hedgehog(coll), mallet(coll)]
    for kind in FRUITS:
        made.append(fruit(coll, kind))
        h = fruit_half(coll, kind)
        if h is not None:
            made.append(h)
    made.append(splat(coll))
    made += [candy(coll, i) for i in range(4)]
    made += [lollipop(coll), floss(coll), gold_star(coll), bomb(coll), basket(coll), candy_cloud(coll)]
    made += [balloon(coll, i) for i in range(4)]
    made += bird(coll, 0, "coral") + bird(coll, 1, "sky")
    made += [player_star(coll, "Item_StarCoral", "coral", "pink_light"), player_star(coll, "Item_StarSky", "sky", "white")]
    made += [ring_item(coll), pole(coll)] + [hot_air(coll, i) for i in range(3)] + zogu_strips(coll)
    made += [koshi_machine(coll), koshi_hoop(coll), basketball(coll)]
    made += muri_frame(coll)
    made += [plush(coll, i) for i in range(8)]
    return {o.name: ta.tri_count(o) for o in made}


def preview():
    """A sheet of the things the games show, in rows, from the front."""
    import os
    from preview import PREVIEWS
    objs = {o.name: o for o in __import__("common").objects(COLL)}
    rows = [
        ["Godit_Mole", "Godit_MoleDizzy", "Godit_MoleGold", "Godit_MoleGoldDizzy", "Godit_Hedgehog", "Godit_Mallet"],
        ["Fruta_Apple", "Fruta_Apple_Half", "Fruta_Orange", "Fruta_Melon", "Fruta_Melon_Half", "Fruta_Banana", "Fruta_Berry",
         "Fruta_Pear", "Fruta_Star", "Fruta_Bomb", "Fruta_Orange_Half", "Fruta_Banana_Half"],
        ["Kap_Candy0", "Kap_Candy1", "Kap_Candy2", "Kap_Candy3", "Kap_Lollipop", "Kap_Floss", "Item_Star", "Item_Bomb",
         "Item_Balloon0", "Item_Balloon1", "Kap_Basket"],
        ["Zogu_Bird0", "Zogu_Bird1", "Zogu_Ring", "Item_StarCoral", "Item_StarSky", "Koshi_Hoop", "Koshi_Ball"],
        ["Zogu_HotAir0", "Zogu_HotAir1", "Zogu_HotAir2", "Godit_Mallet"],
        ["Plush_0", "Plush_1", "Plush_2", "Plush_3", "Plush_4", "Plush_5", "Plush_6", "Plush_7"],
    ]
    saved = {o: (o.location.copy(), o.hide_render) for o in objs.values()}
    for o in bpy_objects():
        if o.type == "MESH":
            o.hide_render = True
    paths = []
    for r, names in enumerate(rows):
        shown = [objs[n] for n in names if n in objs]
        width, bottom, top = kit.lineup(shown, gap=0.12)
        for o in shown:
            o.location.x -= width / 2
            o.hide_render = False
        h = top - bottom
        kit.camera("ItemCam", (0, 6.0, bottom + h * 0.5), (0, 0, bottom + h * 0.5), fov_v_deg=max(8.0, math.degrees(2 * math.atan(max(h, width / 1.8) * 0.6 / 6.0))))
        paths.append(kit.render(os.path.join(PREVIEWS, f"items_{r}.png"), res=(1280, 720)))
        for o in shown:
            o.hide_render = True
    for o, (loc, hid) in saved.items():
        o.location = loc
        o.hide_render = hid
    for o in bpy_objects():
        if o.type == "MESH" and o.users_collection and o.users_collection[0].name == "ArcadeFair":
            o.hide_render = False
    return paths


def bpy_objects():
    import bpy
    return list(bpy.data.objects)
