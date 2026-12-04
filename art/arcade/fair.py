"""Lunapark!'s fair as code (Blender 5.1, headless; build.py --fair), the rework of 2026-11-22 (the user: "a complete
rework of the lunapark game ... very stylized graphics in 3D ... production ready ... like arcade games of production
ready systems ... designed for production, not made by an AI").

A midway at the blue hour, all its bulbs lit: seven striped stalls in a row facing the camera (Unity z = 0 their front,
x = their middles), each with a scalloped awning, a marquee of chasing bulbs and its mascot on top, and inside, its game:

    Godit   (coral)   the whack-a-mole stall: prize shelves behind; its cabinet is an item (items.py), one or two
    Fruta   (leaf)    the fruit stall: a counter with crates, a round board behind for the juice
    Muri    (grape)   the hole-in-the-wall show: a doorway in the back with the walls' track behind, a pool in front
    Kap     (sky)     the sweet shop: a giant gumball machine, jars of sweets
    Zogu    (sun)     the bird house: a painted sky, a birdhouse, a catapult (the game flies in the sky above the fair)
    Koshi   (orange)  the basketball machines (items: one or two side by side)
    Prizes  (pink)    the prize counter: the plush toys won sit on its shelves (items)

Round it: the paved midway with pools of lamplight, lamp posts, string lights across, trees, benches, the ferris wheel
(its rim turns: Wheel_Rim, cabins Wheel_Cabin placed by the game), the carousel (Carousel_Ride turns), the big top, the
hills and the town's lights, the sky dome. Pieces (all at their places unless said):

    Booth_<Name>     each stall (Tundu/Fair; its bulbs chase when the game says so)
    Fair_Ground      the midway's paving and the grass round it
    Fair_Props       lamp posts, string lights, trees, benches, fences, the big top, the wheel's legs, the carousel's base
    Fair_Far         hills, the town, the moon (Tundu/Fair _LITE)
    Fair_Sky         the dome (Tundu/Fair _SKY)
    Wheel_Rim        pivot at the wheel's hub (WHEEL_HUB); Wheel_Cabin pivot where it hangs
    Carousel_Ride    pivot on the carousel's axis at the ground (CAROUSEL)
    Muri_Track       the walls' track behind Muri's doorway
    Muri_Pool        the pool's water (Tundu/Fair; the game ripples nothing: still water, glowing a little)
"""

import math

from mathutils import Vector

from common import (C, arena, ta, BOOTH_COLOURS, FastBuild, U, ball, box, bulb, bulbs_along, circle, clear, col, cone_y, cyl,
                    disc, egg, finish, grid, kit, lump, mix, prism, rbox, rect, ring_pts, rng, shade, slab, star,
                    string_lights, tint, torus, tube, wall)

COLL = "ArcadeFair"

BOOTHS = (("Godit", -15.0), ("Fruta", -9.0), ("Muri", -3.0), ("Kap", 3.0), ("Zogu", 9.0), ("Koshi", 15.0), ("Prizes", 21.0))
HALF_W = 2.5          # a stall's half width
DECK_H = 0.2          # its floor above the midway
BACK_Z = 2.8          # its back wall
WALL_TOP = 3.3
AWN_FRONT = (-0.45, 3.1)    # the awning's front edge (z, y)
AWN_BACK = (BACK_Z + 0.12, 3.5)
MARQUEE = (3.98, 0.02)      # the marquee board's middle (y, z)
MARQUEE_SIZE = (3.5, 0.95, 0.18)

WHEEL_HUB = (-7.5, 11.2, 26.0)
WHEEL_R = 9.0
WHEEL_CABINS = 12
CAROUSEL = (9.5, 0.0, 14.0)
BIG_TOP = (24.0, 0.0, 19.0)

MURI_TRACK_END = 16.0
MURI_DOOR = (2.38, 3.15)    # Muri's doorway: half width, height (the two players' wall is 4.2 m wide with its posts)
FRUTA_COUNTER = 0.6         # Fruta's counter (the chibi behind it shows from the belly up)
POLE_H = 6.3            # the string lights' poles
POOL = (-2.7, -0.25)        # the pool from z0 to z1 (in front of Muri's stall)


# ------------------------------------------------------------------------------------------------- the stall

def awning_y(z):
    (zf, yf), (zb, yb) = AWN_FRONT, AWN_BACK
    return yf + (yb - yf) * (z - zf) / (zb - zf)


def stall(B, cx, colour, opening=None, shelves=False, counter=False):
    """What every stall has. opening = (half width, height) of a doorway in the back wall (Muri's)."""
    c = col(colour)
    dark = shade(colour, 0.72)
    light = tint(colour, "white", 0.25)
    # the deck: planks front to back, a skirt in the booth's colour, a gold edge
    n = 10
    w = 2 * HALF_W
    for i in range(n):
        x0 = cx - HALF_W + w * i / n
        plank = mix(C["wood"], C["wood_light"], 0.35 if i % 3 == 1 else 0.0 if i % 3 == 0 else 0.18)
        B.add(box((x0 + w / n / 2, DECK_H - 0.04, BACK_Z / 2 + 0.02), (w / n - 0.012, 0.08, BACK_Z - 0.04), bevel=0.01), plank)
    B.add(box((cx, DECK_H / 2 - 0.02, BACK_Z / 2), (w - 0.04, DECK_H - 0.08, BACK_Z), bevel=0.02), C["wood_deep"])
    B.add(box((cx, DECK_H / 2, -0.03), (w + 0.06, DECK_H, 0.07), bevel=0.015), c)
    B.add(box((cx, DECK_H + 0.005, -0.06), (w + 0.1, 0.03, 0.05)), C["gold"])
    # the back wall: wide stripes, a wainscot of dark wood with a gold rail
    stripes = 10
    for i in range(stripes):
        x0 = cx - HALF_W + w * i / stripes
        x1 = x0 + w / stripes
        xm = (x0 + x1) / 2
        colour_i = c if i % 2 == 0 else col("cream")
        if opening and abs(xm - cx) < opening[0]:
            B.add(box((xm, (opening[1] + WALL_TOP) / 2, BACK_Z), (x1 - x0, WALL_TOP - opening[1], 0.1)), colour_i)
            continue
        B.add(box((xm, (DECK_H + WALL_TOP) / 2, BACK_Z), (x1 - x0, WALL_TOP - DECK_H, 0.1)), colour_i)
        B.add(box((xm, 0.62, BACK_Z - 0.07), (x1 - x0, 0.84, 0.05)), C["wood_dark"])
        B.add(box((xm, 1.06, BACK_Z - 0.09), (x1 - x0, 0.05, 0.06)), C["gold"])
    # the side walls (darker), framed in front by candy-striped posts with glowing globes
    for s in (-1, 1):
        x = cx + s * (HALF_W - 0.05)
        B.add(box((x, (DECK_H + WALL_TOP) / 2, (0.55 + BACK_Z) / 2), (0.1, WALL_TOP - DECK_H, BACK_Z - 0.55)), dark)
        B.add(box((x - s * 0.06, 0.62, (0.55 + BACK_Z) / 2), (0.03, 0.84, BACK_Z - 0.55)), C["wood_dark"])
        px = cx + s * (HALF_W - 0.06)
        rings = 14
        for k in range(rings):
            y0 = DECK_H + (AWN_FRONT[1] - DECK_H) * k / rings
            B.add(cyl((px, y0, 0.08), 0.085, (AWN_FRONT[1] - DECK_H) / rings + 0.002, segs=12),
                  c if k % 2 == 0 else col("cream"))
        B.add(cyl((px, DECK_H - 0.02, 0.08), 0.12, 0.1, segs=12), C["gold_dark"])
        B.add(ball((px, AWN_FRONT[1] + 0.12, 0.05), 0.15, segs=12, rings=8), col("bulb_warm"), glow=1.0)
        B.add(cyl((px, AWN_FRONT[1] - 0.02, 0.05), 0.11, 0.06, segs=12), C["gold"])
    # the awning: stripes sloping down to the front, a scalloped valance with bulbs
    for i in range(stripes):
        x0 = cx - HALF_W - 0.12 + (w + 0.24) * i / stripes
        x1 = x0 + (w + 0.24) / stripes
        (zf, yf), (zb, yb) = AWN_FRONT, AWN_BACK
        B.add(slab([(x0, yb, zb), (x1, yb, zb), (x1, yf, zf), (x0, yf, zf)], 0.05), c if i % 2 == 0 else col("cream"))
    zf, yf = AWN_FRONT
    B.add(box((cx, yf - 0.06, zf - 0.02), (w + 0.28, 0.16, 0.06), bevel=0.01), c)
    for i in range(stripes):
        xm = cx - HALF_W - 0.12 + (w + 0.24) * (i + 0.5) / stripes
        r = (w + 0.24) / stripes / 2
        half = [(math.cos(a) * r, math.sin(a) * r) for a in (math.pi + math.pi * k / 12 for k in range(13))]
        B.add(prism(half, Vector((xm, yf - 0.14, zf - 0.04)), (1, 0, 0), (0, 1, 0), 0.03, (0, 0, -1)),
              col("cream") if i % 2 == 0 else c)
    bulbs_along(B, [(cx - HALF_W - 0.1, yf - 0.06, zf - 0.07), (cx + HALF_W + 0.1, yf - 0.06, zf - 0.07)], 0.26, r=0.04)
    # the marquee: a navy board on two posts, a light panel in the booth's colour, chasing bulbs all round
    my, mz = MARQUEE
    sx, sy, sz = MARQUEE_SIZE
    for s in (-1, 1):
        B.add(cyl((cx + s * 1.2, awning_y(mz) - 0.05, mz + 0.05), 0.035, my - awning_y(mz), segs=8), C["iron"])
    B.add(rbox((cx, my, mz), (sx, sy, sz), power=6.0), C["navy"])
    B.add(rbox((cx, my, mz - 0.07), (sx - 0.36, sy - 0.3, 0.06), power=8.0), light)
    hx, hy = sx / 2 - 0.09, sy / 2 - 0.09
    zb = mz - sz / 2 - 0.02
    bulbs_along(B, [(cx - hx, my - hy, zb), (cx + hx, my - hy, zb), (cx + hx, my + hy, zb), (cx - hx, my + hy, zb),
                    (cx - hx, my - hy, zb)], 0.21, r=0.042)
    # bulbs along the inside top of the back wall
    string_lights(B, (cx - HALF_W + 0.15, WALL_TOP - 0.12, BACK_Z - 0.12), (cx + HALF_W - 0.15, WALL_TOP - 0.12, BACK_Z - 0.12),
                  0.18, spacing=0.42, r=0.045)
    if shelves:
        prize_shelves(B, cx, colour)
    if counter:
        stall_counter(B, cx, colour)


def prize_shelves(B, cx, colour, ys=(1.55, 2.3), count=7, seed=3):
    """Two shelves of little plush prizes on the back wall."""
    R = rng(seed + int(cx * 7))
    palette = ["coral", "sky", "leaf", "sun", "grape", "pink", "orange", "teal", "cream"]
    for y in ys:
        B.add(box((cx, y, BACK_Z - 0.2), (3.9, 0.06, 0.32), bevel=0.01), C["wood_light"])
        for s in (-1, 1):
            B.add(box((cx + s * 1.85, y - 0.1, BACK_Z - 0.12), (0.05, 0.16, 0.16)), C["gold_dark"])
        for k in range(count):
            x = cx - 1.65 + 3.3 * k / (count - 1) + R.uniform(-0.06, 0.06)
            fur = R.choice(palette)
            little_plush(B, (x, y + 0.03, BACK_Z - 0.22), fur, R.uniform(0.8, 1.1))


def little_plush(B, at, fur, k=1.0):
    """A small teddy sitting on a shelf (the stalls' decoration; the prizes the player wins are items.py's)."""
    x, y, z = at
    f = col(fur)
    belly = tint(fur, "cream", 0.55)
    B.add(egg((x, y + 0.11 * k, z), (0.1 * k, 0.11 * k, 0.085 * k), segs=8, rings=5), f)
    B.add(egg((x, y + 0.1 * k, z - 0.055 * k), (0.06 * k, 0.07 * k, 0.03 * k), segs=6, rings=4), belly)
    B.add(ball((x, y + 0.27 * k, z - 0.01 * k), 0.095 * k, segs=8, rings=5), f)
    for s in (-1, 1):
        B.add(ball((x + s * 0.07 * k, y + 0.35 * k, z), 0.035 * k, segs=6, rings=4), f)
        B.add(ball((x + s * 0.035 * k, y + 0.29 * k, z - 0.085 * k), 0.013 * k, segs=6, rings=4), C["black"])
        B.add(egg((x + s * 0.085 * k, y + 0.04 * k, z - 0.04 * k), (0.04 * k, 0.035 * k, 0.05 * k), segs=8, rings=5), f)
    B.add(ball((x, y + 0.25 * k, z - 0.095 * k), 0.025 * k, segs=6, rings=4), belly)


def stall_counter(B, cx, colour, width=4.4, height=0.78, z=-0.02):
    """A counter across the front of a stall (Fruta's, lower: FRUTA_COUNTER; the prize counter's): the booth's colour with
    cream panels, a wooden top."""
    c = col(colour)
    B.add(box((cx, height / 2, z + 0.28), (width, height, 0.56), bevel=0.02), shade(colour, 0.85))
    panels = 4
    for i in range(panels):
        x = cx - width / 2 + width * (i + 0.5) / panels
        B.add(rbox((x, height * 0.48, z - 0.005), (width / panels - 0.16, height - 0.26, 0.04), power=8.0), col("cream"))
        B.add(rbox((x, height * 0.48, z - 0.02), (width / panels - 0.34, height - 0.42, 0.03), power=8.0), tint(colour, "white", 0.15))
    B.add(box((cx, height + 0.03, z + 0.28), (width + 0.12, 0.06, 0.64), bevel=0.015), C["wood_light"])
    B.add(box((cx, height + 0.005, z - 0.035), (width + 0.14, 0.04, 0.04)), C["gold"])


# ------------------------------------------------------------------------------------------------- toppers

def topper_mole(B, cx):
    y0 = MARQUEE[0] + MARQUEE_SIZE[1] / 2
    z = MARQUEE[1] + 0.05
    B.add(lump((cx, y0 + 0.08, z), (0.55, 0.14, 0.4), seed=2, amp=0.06, flat_bottom=y0), C["wood"])
    B.add(egg((cx, y0 + 0.55, z), (0.36, 0.5, 0.33), segs=16, rings=12), C["skin_mole"])
    B.add(egg((cx, y0 + 0.48, z - 0.18), (0.24, 0.34, 0.18), segs=14, rings=10), C["mole_belly"])
    B.add(egg((cx, y0 + 0.66, z - 0.3), (0.12, 0.09, 0.1), segs=12, rings=8), C["mole_belly"])
    B.add(ball((cx, y0 + 0.7, z - 0.39), 0.06, segs=10, rings=7), C["nose"])
    for s in (-1, 1):
        B.add(ball((cx + s * 0.12, y0 + 0.82, z - 0.27), 0.05, segs=10, rings=7), C["black"])
        B.add(ball((cx + s * 0.12 + 0.015, y0 + 0.84, z - 0.315), 0.016, segs=6, rings=4), C["white"])
        B.add(ball((cx + s * 0.2, y0 + 0.66, z - 0.26), 0.045, segs=8, rings=5), C["pink"])
        B.add(egg((cx + s * 0.34, y0 + 0.18, z - 0.22), (0.11, 0.06, 0.09), segs=10, rings=6), C["mole_belly"])
    B.add(box((cx, y0 + 0.57, z - 0.33), (0.07, 0.06, 0.03)), C["white"])
    # the hard hat
    B.add(egg((cx, y0 + 0.98, z), (0.33, 0.22, 0.3), segs=16, rings=8), C["sun"])
    B.add(cyl((cx, y0 + 0.92, z - 0.05), 0.4, 0.04, segs=20), C["sun_dark"])
    B.add(cyl((cx, y0 + 1.08, z - 0.3), 0.07, 0.04, segs=10, axis=(0, 0, -1)), col("bulb"), glow=1.0)


def topper_melon(B, cx):
    y0 = MARQUEE[0] + MARQUEE_SIZE[1] / 2
    z = MARQUEE[1]
    r = 0.95
    arc = [(math.cos(a) * r, math.sin(a) * r) for a in (math.pi * k / 24 for k in range(25))]
    o = Vector((cx, y0 + 0.02, z + 0.06))
    B.add(prism(arc, o, (1, 0, 0), (0, 1, 0), 0.14, (0, 0, -1)), C["leaf_dark"])
    arc2 = [(math.cos(a) * r * 0.9, math.sin(a) * r * 0.9) for a in (math.pi * k / 24 for k in range(25))]
    B.add(prism(arc2, o - Vector((0, 0, 0.012)), (1, 0, 0), (0, 1, 0), 0.165, (0, 0, -1)), C["mint"])
    arc3 = [(math.cos(a) * r * 0.82, math.sin(a) * r * 0.82) for a in (math.pi * k / 24 for k in range(25))]
    B.add(prism(arc3, o - Vector((0, 0, 0.02)), (1, 0, 0), (0, 1, 0), 0.18, (0, 0, -1)), C["coral"])
    R = rng(7)
    for k in range(11):
        a = math.pi * (0.12 + 0.76 * k / 10)
        rr = r * (0.42 + 0.22 * (k % 2))
        B.add(egg((cx + math.cos(a) * rr, y0 + 0.02 + math.sin(a) * rr, z - 0.13), (0.025, 0.04, 0.015), segs=6, rings=4,
                  rot=(0, 0, 0)), C["black"])


def topper_wall(B, cx):
    """A picture frame with a figure making a star (Muri's sign)."""
    y0 = MARQUEE[0] + MARQUEE_SIZE[1] / 2
    z = MARQUEE[1]
    B.add(rbox((cx, y0 + 0.62, z + 0.02), (1.25, 1.2, 0.12), power=8.0), C["grape_dark"])
    B.add(rbox((cx, y0 + 0.62, z - 0.03), (1.05, 1.0, 0.06), power=8.0), C["grape"])
    o = Vector((cx, y0 + 0.62, z - 0.08))
    fig = [(-0.07, 0.24), (-0.42, 0.42), (-0.46, 0.36), (-0.12, 0.13), (-0.1, -0.08), (-0.3, -0.42), (-0.22, -0.45),
           (0.0, -0.14), (0.22, -0.45), (0.3, -0.42), (0.1, -0.08), (0.12, 0.13), (0.46, 0.36), (0.42, 0.42), (0.07, 0.24)]
    B.add(prism(fig, o, (1, 0, 0), (0, 1, 0), 0.03, (0, 0, -1)), C["cream"])
    B.add(disc((cx, y0 + 0.62 + 0.34, z - 0.1), 0.12, (0, 0, -1), n=16, thick=0.03), C["cream"])
    bulbs_along(B, [(cx - 0.6, y0 + 0.05, z - 0.1), (cx + 0.6, y0 + 0.05, z - 0.1), (cx + 0.6, y0 + 1.19, z - 0.1),
                    (cx - 0.6, y0 + 1.19, z - 0.1), (cx - 0.6, y0 + 0.05, z - 0.1)], 0.19, r=0.035)


def topper_candy(B, cx):
    y0 = MARQUEE[0] + MARQUEE_SIZE[1] / 2
    z = MARQUEE[1]
    cy = y0 + 0.45
    B.add(egg((cx, cy, z), (0.5, 0.36, 0.34), segs=18, rings=12), C["sky"])
    for k in range(5):
        B.add(egg((cx - 0.36 + k * 0.18, cy, z - 0.02), (0.035, 0.34, 0.33), segs=10, rings=10), C["white"])
    for s in (-1, 1):
        B.add(tube([(cx + s * 0.45, cy, z), (cx + s * 0.62, cy, z), (cx + s * 0.84, cy, z)], [0.1, 0.12, 0.3], segs=12, sub=3),
              C["pink_light"])


def topper_bird(B, cx):
    y0 = MARQUEE[0] + MARQUEE_SIZE[1] / 2
    z = MARQUEE[1]
    cy = y0 + 0.5
    B.add(egg((cx, cy, z), (0.44, 0.42, 0.4), segs=18, rings=12), C["sun"])
    B.add(egg((cx, cy - 0.1, z - 0.22), (0.3, 0.26, 0.2), segs=14, rings=10), C["cream"])
    B.add(cyl((cx, cy + 0.05, z - 0.36), 0.11, 0.22, segs=10, r_top=0.0, axis=(0, -0.2, -1)), C["orange"])
    for s in (-1, 1):
        B.add(ball((cx + s * 0.16, cy + 0.16, z - 0.33), 0.065, segs=10, rings=7), C["black"])
        B.add(ball((cx + s * 0.16 + 0.02, cy + 0.18, z - 0.385), 0.02, segs=6, rings=4), C["white"])
        B.add(egg((cx + s * 0.45, cy, z + 0.02), (0.08, 0.26, 0.2), segs=12, rings=8, rot=(0, s * 30, 0)), C["sun_dark"])
        B.add(ball((cx + s * 0.25, cy, z - 0.3), 0.05, segs=8, rings=5), C["pink"])
    for k in (-1, 0, 1):
        B.add(egg((cx + k * 0.06, cy + 0.46, z), (0.035, 0.12, 0.035), segs=8, rings=6, rot=(0, k * 25, 0)), C["orange"])
    for s in (-1, 1):
        B.add(cyl((cx + s * 0.13, y0, z - 0.05), 0.025, 0.12, segs=6), C["orange"])


def topper_ball(B, cx):
    y0 = MARQUEE[0] + MARQUEE_SIZE[1] / 2
    z = MARQUEE[1]
    c = (cx, y0 + 0.48, z)
    r = 0.46
    B.add(ball(c, r, segs=20, rings=14), C["orange"])
    for axis in ("z", "x"):
        B.add(torus(c, r + 0.006, 0.014, axis=axis, segs=5, n=32), C["black"])
    for s in (-1, 1):
        # a curved seam: a circle on the ball's surface round the x axis, set off to one side
        seam = []
        for k in range(29):
            a = 2 * math.pi * k / 28
            yy, zz = math.cos(a) * r * 0.66, math.sin(a) * r * 0.66
            xx = s * math.sqrt(max(0.0, (r + 0.006) ** 2 - yy * yy - zz * zz))
            seam.append((c[0] + xx, c[1] + yy, c[2] + zz))
        B.add(tube(seam, 0.014, segs=5, sub=1, cap=False), C["black"])


def topper_bear(B, cx):
    y0 = MARQUEE[0] + MARQUEE_SIZE[1] / 2
    z = MARQUEE[1]
    cy = y0 + 0.5
    fur = C["wood_light"]
    B.add(ball((cx, cy, z), 0.42, segs=18, rings=12), fur)
    for s in (-1, 1):
        B.add(ball((cx + s * 0.34, cy + 0.32, z + 0.02), 0.15, segs=12, rings=8), fur)
        B.add(ball((cx + s * 0.34, cy + 0.32, z - 0.08), 0.09, segs=10, rings=7), C["pink_light"])
        B.add(ball((cx + s * 0.15, cy + 0.1, z - 0.37), 0.05, segs=10, rings=7), C["black"])
        B.add(ball((cx + s * 0.25, cy - 0.06, z - 0.33), 0.06, segs=8, rings=5), C["pink"])
    B.add(egg((cx, cy - 0.1, z - 0.32), (0.17, 0.13, 0.12), segs=14, rings=9), C["cream"])
    B.add(egg((cx, cy - 0.04, z - 0.43), (0.06, 0.045, 0.04), segs=10, rings=7), C["black"])
    # a bow tie
    for s in (-1, 1):
        B.add(egg((cx + s * 0.1, cy - 0.42, z - 0.25), (0.11, 0.07, 0.05), segs=10, rings=7), C["coral"])
    B.add(ball((cx, cy - 0.42, z - 0.28), 0.05, segs=8, rings=6), C["red"])


# ------------------------------------------------------------------------------------------------- the stalls

def booth_godit(coll):
    cx = dict(BOOTHS)["Godit"]
    B = FastBuild("Booth_Godit")
    stall(B, cx, "coral", shelves=True)
    topper_mole(B, cx)
    # spare mallets on a pegboard on the left wall, hanging by their handles (they floated free before: 2026-11-22)
    s = -1
    face = cx + s * (HALF_W - 0.1)
    B.add(box((face - s * 0.02, 1.62, 1.55), (0.04, 0.78, 1.1), bevel=0.01), C["wood_light"])
    for k, z in enumerate((1.25, 1.85)):
        x = face - s * 0.13
        # the peg (out of the board), the handle hanging from it, the head across the handle's foot with cream ends
        B.add(cyl((face - s * 0.04, 1.88, z), 0.018, 0.14, segs=6, axis=(-s, 0, 0)), C["gold_dark"])
        B.add(cyl((x, 1.46, z), 0.022, 0.44, segs=6, axis=(0, 1, 0)), C["wood"])
        B.add(cyl((x, 1.4, z - 0.15), 0.075, 0.3, segs=12, axis=(0, 0, 1)), C["red" if k == 0 else "sky"])
        for z0 in (z - 0.165, z + 0.125):
            B.add(cyl((x, 1.4, z0), 0.079, 0.04, segs=12, axis=(0, 0, 1)), C["cream"])
    return finish(B, coll)


def booth_fruta(coll):
    cx = dict(BOOTHS)["Fruta"]
    B = FastBuild("Booth_Fruta")
    stall(B, cx, "leaf")
    stall_counter(B, cx, "leaf", height=FRUTA_COUNTER)
    topper_melon(B, cx)
    # the splat board behind: a big round wooden target
    zb = BACK_Z - 0.1
    # (high on the wall: at 1.95 its red middle sat right over the chibi's cap and read as a pom-pom)
    for k, (r, c) in enumerate(((1.1, "wood_dark"), (1.01, "wood_light"), (0.75, "cream"), (0.48, "wood_light"), (0.22, "coral"))):
        B.add(disc((cx, 2.22, zb - 0.03 * k), r, (0, 0, -1), n=40, thick=0.04), C[c])
    # crates of fruit at the ends of the counter
    R = rng(11)
    top = FRUTA_COUNTER + 0.06
    for s in (-1, 1):
        x = cx + s * 1.75
        B.add(box((x, top + 0.17, 0.25), (0.62, 0.34, 0.46), bevel=0.02), C["wood"])
        for k in range(3):
            B.add(box((x, top + 0.07 + k * 0.1, -0.0), (0.64, 0.035, 0.02)), C["wood_dark"])
        fruit = ("coral", "orange", "sun", "leaf")
        for k in range(9):
            fx = x + (k % 3 - 1) * 0.17 + R.uniform(-0.02, 0.02)
            fz = 0.15 + (k // 3) * 0.12
            B.add(ball((fx, top + 0.39 + R.uniform(0, 0.04), fz), 0.085, segs=10, rings=7), C[fruit[(k + (s > 0)) % 4]])
    return finish(B, coll)


def booth_muri(coll):
    cx = dict(BOOTHS)["Muri"]
    B = FastBuild("Booth_Muri")
    stall(B, cx, "grape", opening=MURI_DOOR)
    topper_wall(B, cx)
    # the doorway's portal: a padded arch frame with chasing bulbs
    hw, h = MURI_DOOR
    for s in (-1, 1):
        B.add(rbox((cx + s * (hw + 0.1), (DECK_H + h) / 2, BACK_Z - 0.08), (0.22, h - DECK_H, 0.24), power=6.0), C["grape_dark"])
        bulbs_along(B, [(cx + s * (hw + 0.1), DECK_H + 0.15, BACK_Z - 0.21), (cx + s * (hw + 0.1), h - 0.05, BACK_Z - 0.21)], 0.2,
                    r=0.04)
    B.add(rbox((cx, h + 0.1, BACK_Z - 0.08), (2 * hw + 0.44, 0.22, 0.24), power=6.0), C["grape_dark"])
    bulbs_along(B, [(cx - hw, h + 0.1, BACK_Z - 0.21), (cx + hw, h + 0.1, BACK_Z - 0.21)], 0.2, r=0.04)
    # the platform's front edge: yellow and black hazard stripes (the walls push you off here)
    n = 16
    for i in range(n):
        x0 = cx - HALF_W + 2 * HALF_W * i / n
        B.add(box((x0 + HALF_W / n, DECK_H + 0.004, 0.08), (2 * HALF_W / n, 0.01, 0.16)), C["sun"] if i % 2 == 0 else C["black"])
    return finish(B, coll)


def muri_track(coll):
    """Behind Muri's doorway: the walls' runway to their gate at the far end."""
    cx = dict(BOOTHS)["Muri"]
    B = FastBuild("Muri_Track")
    z0, z1 = BACK_Z - 0.05, MURI_TRACK_END
    hw = MURI_DOOR[0]
    B.add(box((cx, DECK_H / 2, (z0 + z1) / 2), (2 * hw + 0.2, DECK_H, z1 - z0), bevel=0.02), C["navy"])
    # lane lines and rails
    for s in (-1, 1):
        B.add(box((cx + s * (hw - 0.12), DECK_H + 0.04, (z0 + z1) / 2), (0.1, 0.08, z1 - z0)), C["metal"])
        B.add(box((cx + s * (hw + 0.06), 0.5, (z0 + z1) / 2), (0.12, 1.0, z1 - z0), bevel=0.02), C["grape_dark"])
        bulbs_along(B, [(cx + s * (hw + 0.06), 1.04, z0 + 0.3), (cx + s * (hw + 0.06), 1.04, z1 - 0.3)], 0.6, r=0.05)
    for k in range(int((z1 - z0) / 1.2)):
        z = z0 + 0.6 + k * 1.2
        B.add(box((cx, DECK_H + 0.006, z), (2 * hw - 0.4, 0.012, 0.08)), C["plum"])
    # the gate at the far end: a tall frame with a star on top
    for s in (-1, 1):
        B.add(rbox((cx + s * (hw + 0.28), 2.0, z1), (0.35, 4.0, 0.4), power=6.0), C["grape_dark"])
        bulbs_along(B, [(cx + s * (hw + 0.28), 0.3, z1 - 0.21), (cx + s * (hw + 0.28), 3.8, z1 - 0.21)], 0.25, r=0.05)
    B.add(rbox((cx, 4.05, z1), (2 * hw + 1.0, 0.45, 0.45), power=6.0), C["grape_dark"])
    B.add(box((cx, 2.0, z1 + 0.25), (2 * hw + 0.4, 4.0, 0.1)), C["night"])
    B.add(prism(star(0.55, 0.24), Vector((cx, 4.75, z1 - 0.1)), (1, 0, 0), (0, 1, 0), 0.12, (0, 0, -1)), C["gold"], glow=0.6)
    return finish(B, coll)


def muri_pool(coll):
    """The pool in front of Muri's platform: a tiled rim, still blue water glowing a little."""
    cx = dict(BOOTHS)["Muri"]
    z0, z1 = POOL
    w = 2 * HALF_W + 0.2
    rim = FastBuild("Muri_PoolRim")
    for s in (-1, 1):
        rim.add(box((cx + s * (w / 2 + 0.12), 0.12, (z0 + z1) / 2), (0.24, 0.24, z1 - z0 + 0.48), bevel=0.03), C["tile"])
    rim.add(box((cx, 0.12, z0 - 0.12), (w + 0.48, 0.24, 0.24), bevel=0.03), C["tile"])
    # tiles inside the basin's walls, a little below the rim
    rim.add(box((cx, -0.62, (z0 + z1) / 2), (w, 0.06, z1 - z0)), C["water_deep"])
    for side in (-1, 1):
        rim.add(wall((cx + side * w / 2, z0), (cx + side * w / 2, z1), -0.62, 0.0, nu=6, nv=2,
                     facing=(-side, 0, 0)), C["tile_dark"])
    rim.add(wall((cx - w / 2, z0), (cx + w / 2, z0), -0.62, 0.0, nu=12, nv=2, facing=(0, 0, 1)), C["tile_dark"])
    rim.add(wall((cx - w / 2, z1), (cx + w / 2, z1), -0.62, 0.2, nu=12, nv=2, facing=(0, 0, -1)), C["tile_dark"])
    for k in range(int(w / 0.3)):
        x = cx - w / 2 + 0.15 + k * 0.3
        rim.add(box((x, -0.05, z0 + 0.005), (0.28, 0.1, 0.01)), C["tile"] if k % 2 else C["tile_dark"])
    # a ladder
    for s in (-1, 1):
        rim.add(tube([(cx + 2.0 + s * 0.18, -0.2, z0 + 0.1), (cx + 2.0 + s * 0.18, 0.4, z0 + 0.1), (cx + 2.0 + s * 0.18, 0.45, z0 - 0.12)],
                     0.02, segs=6, sub=2), C["metal"])
    rim_obj = finish(rim, coll)
    W = FastBuild("Muri_Pool")
    W.ao = 0.0

    def water(p, n):
        q = Vector((-p.x, p.z, -p.y))
        t = 0.5 + 0.5 * math.sin(q.x * 3.1 + math.sin(q.z * 2.3) * 1.7) * math.sin(q.z * 2.7 + q.x * 0.8)
        return mix(C["water"], C["water_deep"], 0.25 + 0.55 * t)
    W.add(grid(cx - w / 2, cx + w / 2, z0, z1, 26, 12, height=lambda x, z: -0.16), water, glow=0.22)
    return [rim_obj, finish(W, coll, ao=0.0)]


def booth_kap(coll):
    cx = dict(BOOTHS)["Kap"]
    B = FastBuild("Booth_Kap")
    stall(B, cx, "sky")
    topper_candy(B, cx)
    # the giant gumball machine by the left wall, a little smaller: at the back its globe sat right behind the chibi's
    # head whenever it stepped left, and read as a hat (box screenshots, 2026-11-23). From the booth's camera it now stands
    # beside the chibi's head wherever the falling sweets take it.
    S, D = 0.8, 0.195             # its size, and the deck it stands on (everything scaled about it)
    gx, gz = cx - 2.0, 1.65

    def up(y):
        return D + (y - D) * S
    B.add(rbox((gx, up(0.62), gz), (0.95 * S, 0.85 * S, 0.7 * S), power=5.0), C["red"])
    B.add(cyl((gx, up(1.02), gz), 0.5 * S, 0.12 * S, segs=24), C["gold"])
    B.add(ball((gx, up(1.62), gz), 0.62 * S, segs=24, rings=16), tint("sky", "white", 0.75), glow=0.08)
    R = rng(5)
    gum = ("coral", "sun", "leaf", "grape", "pink", "orange", "white", "sky")
    for k in range(34):
        a = R.uniform(-1.3, 1.3)
        e = R.uniform(-0.95, 0.75)
        d = Vector((math.sin(a) * math.cos(e), math.sin(e), -math.cos(a) * math.cos(e)))
        p = Vector((gx, up(1.62), gz)) + d * 0.6 * S
        B.add(ball(tuple(p), 0.07 * S, segs=8, rings=6), C[gum[k % len(gum)]])
    B.add(cyl((gx, up(2.22), gz), 0.18 * S, 0.12 * S, segs=14), C["red"])
    B.add(ball((gx, up(2.38), gz), 0.09 * S, segs=10, rings=7), C["gold"])
    B.add(box((gx, up(0.62), gz - 0.36 * S), (0.32 * S, 0.22 * S, 0.04 * S), bevel=0.01), C["metal"])
    B.add(cyl((gx, up(0.72), gz - 0.38 * S), 0.07 * S, 0.05 * S, segs=12, axis=(0, 0, -1)), C["metal_dark"])
    # jars of sweets on shelves on the right
    for s in (1,):
        x0 = cx + s * 1.45
        for y in (1.25, 2.0):
            B.add(box((x0, y, BACK_Z - 0.2), (1.3, 0.05, 0.3)), C["wood_light"])
            for k in range(3):
                jx = x0 - 0.4 + k * 0.4
                B.add(cyl((jx, y + 0.03, BACK_Z - 0.2), 0.13, 0.3, segs=14), tint("sky", "white", 0.7), glow=0.05)
                B.add(cyl((jx, y + 0.05, BACK_Z - 0.2), 0.115, 0.2, segs=14), C[gum[(k + (y > 1.5) * 3 + (s > 0)) % len(gum)]])
                B.add(cyl((jx, y + 0.33, BACK_Z - 0.2), 0.1, 0.06, segs=14), C["coral"] if k % 2 else C["grape"])
    return finish(B, coll)


def booth_zogu(coll):
    cx = dict(BOOTHS)["Zogu"]
    B = FastBuild("Booth_Zogu")
    stall(B, cx, "sun")
    topper_bird(B, cx)
    # a painted sky on the back wall: clouds; a birdhouse on a post; a catapult with a seat
    for x, y, s in ((-1.4, 2.5, 1.0), (1.3, 2.2, 0.85), (0.1, 2.75, 0.7)):
        B.add(lump((cx + x, y, BACK_Z - 0.12), (0.5 * s, 0.22 * s, 0.06), seed=int(x * 10), amp=0.05), C["white"])
    B.add(cyl((cx - 1.4, DECK_H, 2.2), 0.06, 1.3, segs=10), C["wood_dark"])
    B.add(rbox((cx - 1.4, 1.7, 2.2), (0.45, 0.45, 0.4), power=5.0), C["sky"])
    B.add(slab([(cx - 1.7, 1.86, 1.95), (cx - 1.4, 2.12, 1.95), (cx - 1.4, 2.12, 2.45), (cx - 1.7, 1.86, 2.45)], 0.04), C["red"])
    B.add(slab([(cx - 1.4, 2.12, 1.95), (cx - 1.1, 1.86, 1.95), (cx - 1.1, 1.86, 2.45), (cx - 1.4, 2.12, 2.45)], 0.04), C["red"])
    B.add(disc((cx - 1.4, 1.72, 1.99), 0.08, (0, 0, -1), n=14, thick=0.02), C["black"])
    B.add(box((cx + 1.3, 0.45, 1.9), (0.9, 0.5, 0.6), bevel=0.03), C["wood"])
    B.add(tube([(cx + 1.3, 0.7, 1.9), (cx + 1.35, 1.3, 1.8), (cx + 1.15, 1.75, 1.65)], 0.05, segs=8, sub=3), C["wood_dark"])
    B.add(egg((cx + 1.12, 1.8, 1.62), (0.2, 0.08, 0.16), segs=12, rings=8), C["coral"])
    return finish(B, coll)


def booth_koshi(coll):
    cx = dict(BOOTHS)["Koshi"]
    B = FastBuild("Booth_Koshi")
    stall(B, cx, "orange")
    topper_ball(B, cx)
    # a court on the deck: the paint, a line
    B.add(box((cx, DECK_H + 0.004, 1.4), (4.6, 0.008, 2.6)), tint("orange", "wood_light", 0.55))
    B.add(box((cx, DECK_H + 0.008, 0.25), (4.6, 0.008, 0.06)), C["cream"])
    return finish(B, coll)


def booth_prizes(coll):
    cx = dict(BOOTHS)["Prizes"]
    B = FastBuild("Booth_Prizes")
    stall(B, cx, "pink", counter=True)
    topper_bear(B, cx)
    # three long shelves for the eight plush toys (the items sit on them: their spots in PRIZE_SPOTS)
    for y in PRIZE_SHELVES:
        B.add(box((cx, y - 0.04, BACK_Z - 0.32), (4.4, 0.08, 0.55), bevel=0.015), C["wood_light"])
        B.add(box((cx, y - 0.09, BACK_Z - 0.6), (4.4, 0.04, 0.03)), C["gold"])
    # a ticket machine on the counter: a red box with a roll of tickets spilling
    B.add(rbox((cx + 1.55, 1.05, 0.2), (0.45, 0.5, 0.4), power=5.0), C["red"])
    B.add(box((cx + 1.55, 1.15, -0.01), (0.3, 0.12, 0.02)), C["night"])
    B.add(box((cx + 1.55, 1.15, -0.02), (0.22, 0.05, 0.01)), C["sun"], glow=0.8)
    for k in range(6):
        B.add(box((cx + 1.55, 0.82 - k * 0.0, -0.05 - k * 0.09), (0.16, 0.012, 0.085)), C["coral"] if k % 2 else C["pink_light"])
    return finish(B, coll)


PRIZE_SHELVES = (1.15, 1.85, 2.55)


def prize_spots():
    """Where the eight plush toys sit on the prize counter's shelves (the game places the items)."""
    cx = dict(BOOTHS)["Prizes"]
    spots = []
    rows = ((PRIZE_SHELVES[0], (-1.5, -0.5, 0.5, 1.5)), (PRIZE_SHELVES[1], (-1.0, 0.0, 1.0)), (PRIZE_SHELVES[2], (0.0,)))
    for y, xs in rows:
        for x in xs:
            spots.append((cx + x, y, BACK_Z - 0.35))
    return spots


# ------------------------------------------------------------------------------------------------- the ground

def ground(coll):
    B = FastBuild("Fair_Ground")
    R = rng(21)
    lamps = lamp_spots()

    def lit(colour, x, z, k=1.0):
        warm = 0.0
        for lx, lz in lamps:
            d = math.hypot(x - lx, z - lz)
            warm = max(warm, max(0.0, 1.0 - d / 4.2) ** 1.6)
        # the booths' fronts spill light too
        if -1.2 < z < 0.8:
            warm = max(warm, 0.55 * (1.0 - abs(z + 0.2) / 1.0))
        return mix(colour, C["bulb_warm"], 0.32 * warm * k), warm
    # the midway: big flagstones in a running bond, grout between
    x0, x1, z0, z1 = -26.0, 27.0, -14.0, 0.0
    mx0, mx1 = dict(BOOTHS)["Muri"] - HALF_W - 0.45, dict(BOOTHS)["Muri"] + HALF_W + 0.45
    for gx0, gx1, gz0, gz1 in ((x0 - 0.5, mx0, z0 - 0.5, z1 + 0.4), (mx1, x1 + 0.5, z0 - 0.5, z1 + 0.4),
                               (mx0, mx1, z0 - 0.5, POOL[0] - 0.45), (mx0, mx1, POOL[1] + 0.3, z1 + 0.4)):
        B.add(grid(gx0, gx1, gz0, gz1, 6, 4, height=lambda x, z: -0.01), C["grout"])
    row = 0
    z = z0
    while z < z1 - 0.01:
        h = 1.0
        x = x0 - (0.75 if row % 2 else 0.0)
        while x < x1:
            w = 1.5
            a, b = max(x, x0), min(x + w, x1)
            px0, px1 = dict(BOOTHS)["Muri"] - HALF_W - 0.45, dict(BOOTHS)["Muri"] + HALF_W + 0.45
            in_pool = POOL[0] - 0.45 < z + h / 2 < POOL[1] + 0.3 and a < px1 and b > px0
            if in_pool:
                for (qa, qb) in ((a, min(b, px0)), (max(a, px1), b)):
                    if qb - qa > 0.2:
                        colour, warm = lit(C["pave"], (qa + qb) / 2, z + h / 2)
                        B.add(grid(qa + 0.035, qb - 0.035, z + 0.035, z + h - 0.035, 1, 1, height=lambda x_, z_: 0.0), colour,
                              glow=0.12 * warm)
            elif b - a > 0.2:
                base = mix(C["pave"], C["pave_light"] if R.random() < 0.5 else C["pave_dark"], R.uniform(0.15, 0.6))
                cx_, cz_ = (a + b) / 2, z + h / 2
                colour, warm = lit(base, cx_, cz_)
                B.add(grid(a + 0.035, b - 0.035, z + 0.035, z + h - 0.035, 1, 1, height=lambda x_, z_: 0.0), colour,
                      glow=0.12 * warm)
            x += w
        z += h
        row += 1
    # a band of darker stones along the booths' fronts
    B.add(grid(x0, x1, -0.02, 0.35, 30, 1, height=lambda x, z: 0.004), C["pave_dark"])
    # the grass all round (rolling a little far away), and behind the booths
    def height(x, z):
        d = max(0.0, math.hypot(x * 0.6, z - 10.0) - 34.0)
        return 0.04 * math.sin(x * 0.11) * math.sin(z * 0.13) * min(1.0, d / 6) + min(2.5, d * 0.04) * (0.5 + 0.5 * math.sin(x * 0.05 + z * 0.03))

    def grass(p, n):
        q = Vector((-p.x, p.z, -p.y))
        t = 0.5 + 0.5 * math.sin(q.x * 0.37 + math.sin(q.z * 0.29) * 2.0) * math.sin(q.z * 0.41 + q.x * 0.13)
        return mix(C["grass_dark"], C["grass_light"], t * 0.7)
    for (gx0, gx1, gz0, gz1, nx, nz) in ((-90, 90, 0.35, 120, 36, 30), (-90, -26.5, -40, 0.35, 12, 8), (27.5, 90, -40, 0.35, 12, 8),
                                         (-26.5, 27.5, -40, -14.5, 12, 5)):
        B.add(grid(gx0, gx1, gz0, gz1, nx, nz, height=lambda x, z: -0.02 + height(x, z)), grass)
    # paths of packed earth to the wheel, the carousel and the big top
    for (ax, az), (bx, bz) in (((-7.5, 3.0), (-7.5, 20.0)), ((6.0, 3.0), (9.5, 9.0)), ((18.0, 3.0), (23.0, 13.0))):
        n = 8
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n
            p0 = (ax + (bx - ax) * t0, az + (bz - az) * t0)
            p1 = (ax + (bx - ax) * t1, az + (bz - az) * t1)
            dx, dz = p1[0] - p0[0], p1[1] - p0[1]
            L = math.hypot(dx, dz)
            nx_, nz_ = -dz / L * 0.9, dx / L * 0.9
            B.add(slab([(p0[0] - nx_, 0.01, p0[1] - nz_), (p0[0] + nx_, 0.01, p0[1] + nz_), (p1[0] + nx_, 0.01, p1[1] + nz_),
                        (p1[0] - nx_, 0.01, p1[1] - nz_)], 0.005), C["dirt"])
    return finish(B, coll, ao=0.5)


def lamp_spots():
    """The lamp posts along the midway (x, z): between the booths, and a row across the front."""
    spots = [(x, -0.75) for x in (-18.0, -12.0, -6.0, 0.0, 6.0, 12.0, 18.0, 24.0)]
    spots += [(x, -11.0) for x in (-20.0, -10.0, 0.0, 10.0, 20.0)]
    return spots


# ------------------------------------------------------------------------------------------------- props

def lamp_post(B, x, z, h=3.4):
    B.add(cyl((x, 0.0, z), 0.16, 0.18, segs=12), C["iron"])
    B.add(cyl((x, 0.18, z), 0.1, 0.25, segs=12, r_top=0.07), C["iron"])
    B.add(cyl((x, 0.43, z), 0.055, h - 0.75, segs=8), C["iron"])
    B.add(ball((x, 0.9, z), 0.08, segs=8, rings=6), C["gold_dark"])
    B.add(cyl((x, h - 0.33, z), 0.12, 0.06, segs=10), C["iron"])
    B.add(ball((x, h - 0.08, z), 0.22, segs=14, rings=10), col("bulb_warm"), glow=1.0)
    B.add(cone_y((x, h + 0.1, z), 0.14, 0.18, segs=10), C["iron"])
    B.add(ball((x, h + 0.3, z), 0.04, segs=6, rings=4), C["gold"])


def tree(B, x, z, s=1.0, seed=0, kind="round"):
    R = rng(seed)
    B.add(tube([(x, 0.0, z), (x + 0.05 * s, 1.0 * s, z), (x - 0.03 * s, 1.8 * s, z)], [0.18 * s, 0.13 * s, 0.1 * s], segs=8, sub=2),
          C["wood_deep"])
    if kind == "round":
        balls = [((0.0, 2.4, 0.0), 1.05), ((0.6, 2.1, 0.2), 0.75), ((-0.55, 2.15, -0.1), 0.78), ((0.1, 2.95, -0.1), 0.72),
                 ((0.0, 2.2, -0.55), 0.7)]
        for k, ((bx, by, bz), r) in enumerate(balls):
            B.add(lump((x + bx * s, by * s, z + bz * s), (r * s, r * s * 0.9, r * s), seed=seed + k, amp=0.08, subdiv=2),
                  lambda p, n, s_=s: mix(C["grass_dark"], C["grass_light"], max(0.0, min(1.0, ((p.z) / s_ - 1.6) / 1.8))),
                  sphere=(kit.U(x, 2.4 * s, z), 0.75))
    else:
        for k in range(4):
            y = 1.3 * s + k * 0.62 * s
            r = (1.05 - k * 0.22) * s
            B.add(cone_y((x, y, z), r, 1.0 * s, segs=10), mix(C["grass_dark"], C["grass_light"], k / 4.0), sphere=(kit.U(x, y, z), 0.5))


def bench(B, x, z, yaw=0.0):
    c, s_ = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))

    def P(dx, dy, dz):
        return (x + dx * c + dz * s_, dy, z - dx * s_ + dz * c)
    for k in range(3):
        B.add(box(P(0, 0.45, -0.12 + k * 0.12), (1.5, 0.04, 0.1), yaw=yaw), C["wood"])
    for k in range(2):
        B.add(box(P(0, 0.62 + k * 0.14, 0.22), (1.5, 0.1, 0.03), yaw=yaw), C["wood"])
    for sx in (-0.65, 0.65):
        B.add(box(P(sx, 0.22, 0.0), (0.06, 0.44, 0.45), yaw=yaw), C["iron"])
        B.add(box(P(sx, 0.62, 0.22), (0.06, 0.4, 0.05), yaw=yaw), C["iron"])


def fence(B, a, b, h=0.9):
    ax, az = a
    bx, bz = b
    L = math.hypot(bx - ax, bz - az)
    n = max(1, int(L / 0.35))
    for k in range(n + 1):
        t = k / n
        x, z = ax + (bx - ax) * t, az + (bz - az) * t
        B.add(box((x, h / 2, z), (0.06, h, 0.06)), C["cream"])
        B.add(cone_y((x, h, z), 0.05, 0.1, segs=4), C["cream"])
    for y in (0.3, h - 0.15):
        B.add(tube([(ax, y, az), (bx, y, bz)], 0.025, segs=6, sub=1, cap=False), C["cream_dark"])


def props(coll):
    B = FastBuild("Fair_Props")
    for x, z in lamp_spots():
        lamp_post(B, x, z)
    # string lights high over the midway: from tall poles between the stalls to poles far in front (overhead from the
    # midway's camera, above the booths' own cameras)
    back = [(x, 1.15) for x in (-18.0, -12.0, -6.0, 0.0, 6.0, 12.0, 18.0, 24.0)]
    front = [(x, -16.0) for x in (-16.0, -4.0, 8.0, 20.0)]
    for x, z in back + front:
        B.add(cyl((x, 0.0, z), 0.07, POLE_H, segs=8), C["iron"])
        B.add(ball((x, POLE_H + 0.05, z), 0.09, segs=8, rings=6), C["gold"])
    for bx, bz in back:
        fx, fz = min(front, key=lambda f: abs(f[0] - bx))
        string_lights(B, (bx, POLE_H - 0.1, bz), (fx, POLE_H - 0.1, fz), 1.1, spacing=0.95, r=0.07)
    # trees behind the stalls and round the midway
    spots = [(-24.5, 6.0, 1.1, "round"), (-19.0, 8.5, 0.9, "pine"), (-12.5, 7.0, 1.0, "round"), (-1.0, 22.0, 1.2, "round"),
             (2.5, 25.0, 1.0, "pine"), (15.0, 8.0, 1.05, "round"), (18.5, 26.0, 1.2, "pine"), (30.0, 6.0, 1.1, "round"),
             (-30.0, -6.0, 1.2, "round"), (31.0, -8.0, 1.0, "pine"), (-16.0, 28.0, 1.3, "round"), (-28.0, 18.0, 1.4, "pine"),
             (33.0, 24.0, 1.3, "round"), (6.5, 30.0, 1.1, "round"), (-33.0, -16.0, 1.3, "pine"), (34.0, -18.0, 1.2, "round")]
    for k, (x, z, s, kind) in enumerate(spots):
        tree(B, x, z, s, seed=k * 3 + 1, kind=kind)
    # benches facing the booths, planters
    for x in (-21.0, -4.5, 13.5, 26.0):
        bench(B, x, -7.0, yaw=180.0)
    for x in (-27.0, 28.0):
        fence(B, (x, 0.5), (x, -13.0))
    wheel_base(B)
    carousel_base(B)
    big_top(B)
    return finish(B, coll, ao=1.2)


# ------------------------------------------------------------------------------------------------- the ferris wheel

def wheel_base(B):
    hx, hy, hz = WHEEL_HUB
    for s in (-1, 1):
        for fz in (-1, 1):
            B.add(tube([(hx + s * 0.75, hy, hz + fz * 0.0), (hx + s * 5.2, 0.0, hz + fz * 1.6)], [0.22, 0.32], segs=10, sub=1),
                  C["metal"])
        B.add(tube([(hx + s * 0.75, hy, hz), (hx + s * 0.75, hy + 0.01, hz)], 0.4, segs=12, sub=1), C["metal_dark"])
    B.add(cyl((hx - 0.9, hy, hz), 0.35, 1.8, segs=16, axis=(1, 0, 0)), C["metal_dark"])
    # the platform where you get on
    B.add(box((hx, 0.25, hz - 2.4), (3.4, 0.5, 2.2), bevel=0.04), C["grape_dark"])
    B.add(box((hx, 0.52, hz - 2.4), (3.6, 0.06, 2.4)), C["gold"])
    bulbs_along(B, [(hx - 1.75, 0.52, hz - 3.6), (hx + 1.75, 0.52, hz - 3.6)], 0.3, r=0.05)


def wheel_rim(coll):
    """The wheel's turning part, its pivot at the hub (the game turns it about z and places the cabins)."""
    B = FastBuild("Wheel_Rim")
    R = WHEEL_R
    for side in (-0.55, 0.55):
        for r, th, colour in ((R, 0.13, "metal"), (R * 0.84, 0.08, "metal")):
            B.add(tube([(math.cos(2 * math.pi * k / 48) * r, math.sin(2 * math.pi * k / 48) * r, side) for k in range(49)], th,
                       segs=8, sub=1, cap=False), C[colour])
        for k in range(WHEEL_CABINS):
            a = 2 * math.pi * (k + 0.5) / WHEEL_CABINS
            B.add(tube([(0, 0, side * 0.5), (math.cos(a) * R, math.sin(a) * R, side)], 0.06, segs=6, sub=1, cap=False), C["metal"])
            bulbs_along(B, [(math.cos(a) * 1.4, math.sin(a) * 1.4, side - 0.12 * (1 if side < 0 else -1)),
                            (math.cos(a) * R * 0.97, math.sin(a) * R * 0.97, side - 0.12 * (1 if side < 0 else -1))], 1.35,
                        r=0.07, colours=("bulb", "bulb_pink", "bulb_blue"), start=k)
    # cross bars at the rim, the cabins' axles, bulbs round the rim
    for k in range(WHEEL_CABINS):
        a = 2 * math.pi * k / WHEEL_CABINS
        B.add(tube([(math.cos(a) * R, math.sin(a) * R, -0.6), (math.cos(a) * R, math.sin(a) * R, 0.6)], 0.07, segs=6, sub=1,
                   cap=False), C["metal_dark"])
    n = 36
    for side in (-0.7, 0.7):
        for k in range(n):
            a = 2 * math.pi * k / n
            bulb(B, (math.cos(a) * (R + 0.18), math.sin(a) * (R + 0.18), side), 0.08, group=(k % 3) + 1,
                 colour=("bulb", "bulb_pink", "bulb_blue")[k % 3])
    B.add(cyl((0, 0, -0.95), 0.6, 1.9, segs=18, axis=(0, 0, 1)), C["gold_dark"])
    B.add(disc((0, 0, -0.96), 0.9, (0, 0, -1), n=24, thick=0.04), C["coral"])
    B.add(prism(star(0.7, 0.3), Vector((0, 0, -1.0)), (1, 0, 0), (0, 1, 0), 0.06, (0, 0, -1)), C["sun"], glow=0.7)
    return finish(B, coll, ground=False)


def wheel_cabin(coll):
    """One cabin, its pivot where it hangs from the rim's axle (the game keeps it upright)."""
    B = FastBuild("Wheel_Cabin")
    B.add(tube([(0, 0, 0), (0, -0.55, 0)], 0.04, segs=6, sub=1), C["metal_dark"])
    B.add(rbox((0, -1.15, 0), (1.3, 1.0, 1.0), power=4.0), C["coral"])
    B.add(rbox((0, -1.05, 0), (1.34, 0.42, 1.04), power=6.0), C["cream"])
    B.add(egg((0, -0.6, 0), (0.72, 0.18, 0.6), segs=14, rings=7), C["coral"])
    B.add(ball((0, -0.42, 0), 0.09, segs=8, rings=6), C["gold"])
    B.add(box((0, -1.66, 0), (1.2, 0.06, 0.9)), C["navy"])
    for s in (-1, 1):
        B.add(ball((s * 0.56, -0.68, -0.4), 0.05, segs=6, rings=4), col("bulb"), glow=1.0)
    return finish(B, coll, ground=False)


# ------------------------------------------------------------------------------------------------- the carousel

def carousel_base(B):
    x, _, z = CAROUSEL
    B.add(cyl((x, 0.0, z), 4.6, 0.32, segs=40), C["grape_dark"])
    B.add(cyl((x, 0.3, z), 4.7, 0.05, segs=40), C["gold"])
    for k in range(40):
        a = 2 * math.pi * k / 40
        bulb(B, (x + math.cos(a) * 4.62, 0.2, z + math.sin(a) * 4.62), 0.05, group=(k % 3) + 1)


def carousel_ride(coll):
    """The carousel's turning part, its pivot on its axis at the ground: the floor, the horses on their poles, the
    centre drum and the striped canopy with its bulbs."""
    B = FastBuild("Carousel_Ride")
    r = 4.4
    B.add(cyl((0, 0.32, 0), r, 0.12, segs=40), C["wood_light"])
    # the centre drum: mirrored panels and bulbs
    B.add(cyl((0, 0.44, 0), 1.2, 2.9, segs=16), C["navy"])
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        B.add(box((math.cos(a) * 1.18, 1.85, math.sin(a) * 1.18), (0.7, 1.6, 0.04), yaw=-math.degrees(a) + 90), C["gold"])
        B.add(box((math.cos(a) * 1.2, 1.85, math.sin(a) * 1.2), (0.55, 1.4, 0.04), yaw=-math.degrees(a) + 90),
              tint("sky", "white", 0.5), glow=0.25)
    # the canopy: a striped cone, a scalloped rim with bulbs, a flag
    segs = 16
    for k in range(segs):
        a0, a1 = 2 * math.pi * k / segs, 2 * math.pi * (k + 1) / segs
        colour = C["coral"] if k % 2 == 0 else C["cream"]
        tip = (0, 5.4, 0)
        rr = r + 0.3
        B.add(slab([tip, (math.cos(a1) * rr, 3.55, math.sin(a1) * rr), (math.cos(a0) * rr, 3.55, math.sin(a0) * rr), tip], 0.04),
              colour)
        am = (a0 + a1) / 2
        half = [(math.cos(t) * 0.48, math.sin(t) * 0.48) for t in (math.pi + math.pi * q / 10 for q in range(11))]
        c_ = Vector((math.cos(am) * rr, 3.5, math.sin(am) * rr))
        out = Vector((math.cos(am), 0, math.sin(am)))
        side = Vector((-math.sin(am), 0, math.cos(am)))
        B.add(prism(half, c_, side, (0, 1, 0), 0.03, out), C["cream"] if k % 2 == 0 else C["coral"])
        bulb(B, (math.cos(a0) * (rr + 0.04), 3.52, math.sin(a0) * (rr + 0.04)), 0.07, group=(k % 3) + 1)
    B.add(cyl((0, 3.4, 0), r + 0.32, 0.16, segs=32), C["gold"])
    B.add(cyl((0, 5.3, 0), 0.05, 0.9, segs=6), C["metal_dark"])
    B.add(prism([(0, 0), (0.6, -0.18), (0, -0.36)], Vector((0.03, 6.15, 0)), (1, 0, 0), (0, 1, 0), 0.02, (0, 0, -1), back=True),
          C["sun"])
    # horses: on gold poles, two rings of them
    R = rng(9)
    colours = ("cream", "white", "pink_light", "mint", "sun")
    for ring_r, count, off in ((3.4, 10, 0.0), (2.3, 7, 0.5)):
        for k in range(count):
            a = 2 * math.pi * (k + off) / count
            x, z = math.cos(a) * ring_r, math.sin(a) * ring_r
            B.add(cyl((x, 0.38, z), 0.035, 3.1, segs=6), C["gold"])
            facing = Vector((-math.sin(a), 0, math.cos(a)))
            horse(B, Vector((x, 1.25 + 0.15 * math.sin(k * 1.7), z)), facing, C[colours[(k + int(ring_r)) % len(colours)]])
    return finish(B, coll, ao=1.0)


def horse(B, c, facing, colour):
    f = facing.normalized()
    side = Vector((f.z, 0, -f.x))
    body = c
    B.add(tube([tuple(body - f * 0.42), tuple(body), tuple(body + f * 0.42)], [0.16, 0.2, 0.16], segs=10, sub=2), colour)
    neck = body + f * 0.4 + Vector((0, 0.32, 0))
    B.add(tube([tuple(body + f * 0.32 + Vector((0, 0.08, 0))), tuple(neck)], [0.12, 0.1], segs=8, sub=1), colour)
    head = neck + f * 0.14 + Vector((0, 0.02, 0))
    B.add(egg(tuple(head), (0.11, 0.1, 0.11), segs=10, rings=7), colour)
    B.add(egg(tuple(head + f * 0.13 - Vector((0, 0.03, 0))), (0.07, 0.065, 0.08), segs=8, rings=6), colour)
    B.add(tube([tuple(neck + Vector((0, 0.1, 0)) - f * 0.08), tuple(body + f * 0.15 + Vector((0, 0.22, 0)))], 0.05, segs=6, sub=1),
          C["coral"])
    B.add(box(tuple(body + Vector((0, 0.17, 0))), (0.32, 0.06, 0.38), yaw=-math.degrees(math.atan2(f.z, f.x)) + 90), C["coral"])
    for s in (-1, 1):
        for fb in (-1, 1):
            hip = body + side * 0.09 * s + f * 0.3 * fb - Vector((0, 0.08, 0))
            B.add(tube([tuple(hip), tuple(hip - Vector((0, 0.28, 0)) + f * 0.12 * fb), tuple(hip - Vector((0, 0.42, 0)) + f * 0.05 * fb)],
                       [0.045, 0.04, 0.035], segs=6, sub=1), colour)
    B.add(tube([tuple(body - f * 0.4 + Vector((0, 0.05, 0))), tuple(body - f * 0.62 - Vector((0, 0.15, 0)))], [0.05, 0.02], segs=6,
               sub=1), C["sun"])


def big_top(B):
    x, _, z = BIG_TOP
    r = 6.0
    segs = 20
    for k in range(segs):
        a0, a1 = 2 * math.pi * k / segs, 2 * math.pi * (k + 1) / segs
        c = C["red"] if k % 2 == 0 else C["cream"]
        B.add(slab([(x + math.cos(a0) * r, 0.0, z + math.sin(a0) * r), (x + math.cos(a1) * r, 0.0, z + math.sin(a1) * r),
                    (x + math.cos(a1) * r, 3.6, z + math.sin(a1) * r), (x + math.cos(a0) * r, 3.6, z + math.sin(a0) * r)], 0.06), c)
        B.add(slab([(x, 9.0, z), (x + math.cos(a1) * (r + 0.6), 3.6, z + math.sin(a1) * (r + 0.6)),
                    (x + math.cos(a0) * (r + 0.6), 3.6, z + math.sin(a0) * (r + 0.6)), (x, 9.0, z)], 0.06), c)
        bulb(B, (x + math.cos(a0) * (r + 0.62), 3.55, z + math.sin(a0) * (r + 0.62)), 0.08, group=(k % 3) + 1)
    B.add(cyl((x, 8.9, z), 0.07, 1.5, segs=6), C["metal_dark"])
    B.add(prism([(0, 0), (1.0, -0.25), (0, -0.5)], Vector((x + 0.05, 10.35, z)), (1, 0, 0), (0, 1, 0), 0.02, (0, 0, -1), back=True),
          C["sun"])
    # the entrance: a dark doorway with a gold frame, facing the midway
    a = math.radians(-120.0)
    ex, ez = x + math.cos(a) * (r + 0.04), z + math.sin(a) * (r + 0.04)
    B.add(box((ex, 1.3, ez), (1.8, 2.6, 0.08), yaw=-math.degrees(a) + 90), C["night"])
    B.add(box((ex, 2.65, ez), (2.0, 0.12, 0.12), yaw=-math.degrees(a) + 90), C["gold"])


# ------------------------------------------------------------------------------------------------- far away

def far(coll):
    B = FastBuild("Fair_Far")
    R = rng(33)
    # rings of hills (a darker near one, a paler far one), the town's houses with lit windows on the near hills
    for (dist, h, colour, seed) in ((95.0, 14.0, "hill_near", 1), (150.0, 26.0, "hill", 2), (230.0, 40.0, "hill_far", 3)):
        pts_top, pts_bot = [], []
        n = 90
        for k in range(n + 1):
            a = math.radians(-180 + 360 * k / n)
            d = dist * (1 + 0.08 * math.sin(a * 5 + seed))
            hh = h * (0.45 + 0.35 * math.sin(a * 3.0 + seed * 1.7) + 0.2 * math.sin(a * 7.3 + seed))
            x, z = math.sin(a) * d, math.cos(a) * d + 10.0
            pts_top.append((x, max(1.0, hh), z))
            pts_bot.append((x, -2.0, z))

        def make(bm, top=pts_top, bot=pts_bot):
            vt = [bm.verts.new(U(*p)) for p in top]
            vb = [bm.verts.new(U(*p)) for p in bot]
            faces = []
            for k in range(len(top) - 1):
                faces.append(bm.faces.new((vb[k], vb[k + 1], vt[k + 1], vt[k])))
            for f in faces:
                f.normal_update()
                mid = f.calc_center_median()
                if f.normal.dot(U(0, 0, 10) - mid) < 0:
                    f.normal_flip()
        B.add(make, lambda p, n, c_=colour: mix(C[c_], C["plum"], max(0.0, min(1.0, (p.z) / 30.0)) * 0.3))
    # the town on the near hills, toward the back: little houses with lit windows
    for k in range(70):
        a = math.radians(R.uniform(-75, 75))
        d = R.uniform(70, 88)
        x, z = math.sin(a) * d, math.cos(a) * d + 10.0
        y = R.uniform(0.5, 4.0)
        w, h = R.uniform(1.6, 3.2), R.uniform(1.6, 3.4)
        yaw = -math.degrees(a)
        B.add(box((x, y + h / 2, z), (w, h, 1.6), yaw=yaw), C["night"])
        B.add(slab([(x - w * 0.55 * math.cos(a), y + h, z + w * 0.55 * math.sin(a)),
                    (x + w * 0.55 * math.cos(a), y + h, z - w * 0.55 * math.sin(a)),
                    (x + 0.01, y + h + 0.9, z), (x - 0.01, y + h + 0.9, z)], 0.3), C["ink"])
        for j in range(R.randint(1, 3)):
            if R.random() < 0.75:
                off = (j - 1) * w * 0.28
                B.add(box((x + off * math.cos(a) - 0.82 * math.sin(a), y + h * R.uniform(0.35, 0.7), z - off * math.sin(a) - 0.82 * math.cos(a)),
                          (0.42, 0.5, 0.05), yaw=yaw), col("bulb_warm"), glow=1.0)
    # the moon with its halo
    mx, my, mz = -70.0, 78.0, 190.0
    B.add(disc((mx, my, mz), 9.0, (0.35, -0.38, -1.0), n=40, thick=0.5), tint("cream", "white", 0.5), glow=1.0)
    B.add(disc((mx + 2.5, my + 1.5, mz - 0.4), 2.2, (0.35, -0.38, -1.0), n=20, thick=0.2), tint("cream", "sky", 0.25), glow=1.0)
    B.add(disc((mx - 3.0, my - 2.5, mz - 0.4), 1.5, (0.35, -0.38, -1.0), n=16, thick=0.2), tint("cream", "sky", 0.25), glow=1.0)
    return finish(B, coll, ground=False)


def sky(coll):
    def colour(d):
        # the blue hour: deep indigo above, violet, a warm pink-orange band low behind the fair (+z), cooler behind you
        up = max(0.0, d.y)
        warm = max(0.0, d.z) ** 1.5 * max(0.0, 1.0 - up * 3.2) ** 2
        base = kit.ramp([(0.0, C["pink"]), (0.08, "#B46AB0"), (0.22, "#5A3E92"), (0.45, "#2B2A6A"), (1.0, C["night"])], up)
        base = mix(base, "#FF9E7A", warm * 0.85)
        return mix(base, "#2A2F6A", max(0.0, -d.z) * max(0.0, 1.0 - up * 2.0) * 0.5)
    return arena.sky_dome(coll, "Fair_Sky", colour, segs=48, rings=24, radius=420.0)




# ------------------------------------------------------------------------------------------------- all

def build():
    coll = clear(COLL)
    made = [booth_godit(coll), booth_fruta(coll), booth_muri(coll), booth_kap(coll), booth_zogu(coll), booth_koshi(coll),
            booth_prizes(coll), muri_track(coll), *muri_pool(coll), ground(coll), props(coll), far(coll), sky(coll),
            wheel_rim(coll), wheel_cabin(coll), carousel_ride(coll)]
    return {o.name: ta.tri_count(o) for o in made}
