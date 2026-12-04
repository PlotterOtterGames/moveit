"""Shpata!'s four duelling places as code (Blender 5.1, headless; build.py --arena runs it), the overhaul of 2026-11-24.
Every duel is on a platform over water (or clouds): pushed off its end = the round lost, a splash (Wii Sports Resort's
Swordplay). The climb goes higher and stranger, like Superboks!'s:

    lake    Liqeni: a wooden jetty on a turquoise lake on a summer morning, a castle on the shore, a stand of villagers,
            cypresses and olive trees, a white village, the mountains
    ship    Anija: a plank bridge between two pirate ships at sunset, the pirates' ship big behind the opponent (sails, a
            skull flag, the crew on the rails), islands with palms, the sun going down into the sea
    castle  Kalaja: a stone bridge over the moat to the castle's gate at night, torches, banners, the knights and the town
            on the walls, the moon
    clouds  Retë: a floating walkway of old stones with glowing runes above a sea of clouds at dusk, crystals, floating
            islands with waterfalls, the Dragon's peak behind

Like Superboks!'s arenas there are no textures: every vertex carries what Tundu/Place needs (runner/kit.py: the colour,
baked ambient occlusion in its alpha, uv0 = (plank index, glow)), lit at the vertices on the box. Unity coordinates
through kit.U: x right, y up, z along the duel (toward the opponent's end); the platform's middle at the origin, its top
PLAT_Y up, its ends at +-HALF (where the fighters fall in). Exported into Assets/Games/Sword/Art/Places.fbx:

    Platform_<Place>  the walkway's top: 24 planks, each its index in uv0.x (Tundu/Place's _PLANKS drops the ones past
                      the ends in sudden death)
    <Place>_Set       everything near (the supports, the shore, the ships, the walls, the crowd's stands): Tundu/Place
    <Place>_Far       the far hills, islands, mountains: Tundu/Place _LITE
    <Place>_Sky       a dome with its colours painted in: Tundu/Place _SKY
                      (with the sun or the moon in it: uv0.x 1 = drawn a hair in front of the dome)
    <Place>_Water     the water, vertex colour alpha = foam (round the posts, along a shore): Tundu/Place _WATER (it moves
                      and ripples by its world position); the clouds' place has Clouds_Sea instead (puffs: _LITE)
    <Place>_Glow      lanterns' and torches' halos (additive): Tundu/ArenaGlow
The crowd's seats go to Art/place_seats_<place>.txt ("x y z yaw" lines, Sporte!'s Fans reads them).
"""

import json
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.noise import noise

HERE = os.path.dirname(os.path.abspath(__file__))
for sub in ("tools", "runner", "boxing"):
    p = os.path.join(HERE, "..", sub)
    if p not in sys.path:
        sys.path.insert(0, p)
import tundu_art as ta  # noqa: E402
import kit  # noqa: E402   (Vrapo!'s kit: Build, U, blob, rock_shape...)
import arena as ba  # noqa: E402   (Superboks!'s arena helpers: box, cyl, ball, grid, prism, rope, sag, sky_dome)
from kit import Build, U, blob, crystal, mix, ramp, rock_shape  # noqa: E402
from arena import FastBuild, UP, _orient, ball, box, by_y, circle, cyl, grid, noisy, prism, rect, rope, sag, star  # noqa: E402

UNITY_ART = os.path.join(ta.REPO, "unity", "MoveItGames", "Assets", "Games", "Sword", "Art")
STAGES = ("lake", "ship", "castle", "clouds")
PREFIX = {"lake": "Lake", "ship": "Ship", "castle": "Castle", "clouds": "Clouds"}

PLAT_Y = 0.9          # the walkway's top above the water
HALF = 3.0            # its ends (where the fighters fall in) from its middle
PLAT_W = 1.25         # half its width
PLANKS = 24           # planks along it (0.25 m each)
PLANK = 2 * HALF / PLANKS

SEATS = {}


def seat(stage, x, y, z, yaw):
    SEATS.setdefault(stage, []).append((x, y, z, yaw))


def plank_z(i):
    return -HALF + PLANK * (i + 0.5)


# ------------------------------------------------------------------------------------------------- the platform

def platform(coll, stage, colours, stone=False, runes=None, light=None):
    """The walkway's top: 24 planks (or rows of stone slabs), each its own part with its index in uv0.x (the sway slot);
    `colours` = a list of plank colours, `runes` = a glowing colour in the gaps between stones (the clouds' place),
    `light` = Lights baked into its colours and glow (the castle's torches)."""
    B = FastBuild(f"Platform_{PREFIX[stage]}")
    B.ao = 0.5
    rnd = random.Random(7)
    for i in range(PLANKS):
        z = plank_z(i)
        c = colours[i % len(colours)] if not stone else colours[rnd.randrange(len(colours))]
        if stone:
            # two or three slabs across the row, a hair apart, edges bevelled
            n = 2 + (i % 2)
            gap = 0.02
            w = (2 * PLAT_W - gap * (n - 1)) / n
            for k in range(n):
                x = -PLAT_W + w * 0.5 + k * (w + gap) + (0.12 if i % 2 else 0.0) * (1 if k == 0 else 0)
                rule = noisy(c, mix(c, "#000000", 0.18), 2.2, seed=i * 3 + k)
                B.add(box((x, PLAT_Y - 0.11, z), (w - 0.01, 0.22, PLANK - 0.025), bevel=0.03),
                      light.colour(rule) if light else rule, sway=float(i), glow=light.glow() if light else 0.0)
        else:
            B.add(box((0, PLAT_Y - 0.05, z), (2 * PLAT_W, 0.1, PLANK - 0.02), bevel=0.012),
                  noisy(c, mix(c, "#3A2418", 0.25), 3.0, seed=i), sway=float(i))
            # nail heads over the stringers
            for x in (-PLAT_W + 0.12, PLAT_W - 0.12):
                B.add(ball((x, PLAT_Y + 0.002, z), (0.014, 0.006, 0.014), segs=6, rings=4), "#4A3A3A", sway=float(i))
    if runes:
        # glowing lines in the gaps between the rows (each with its row)
        for i in range(PLANKS):
            z = plank_z(i) + PLANK * 0.5 - 0.006
            B.add(box((0, PLAT_Y - 0.03, z), (2 * PLAT_W - 0.1, 0.03, 0.012)), runes, sway=float(i), glow=0.85)
    return B.to_object(coll)


def supports(B, colour, wet, posts=True, beam=True):
    """Under the walkway: two stringers along it, cross beams, posts down into the water every metre (a dark wet band
    at the waterline)."""
    if beam:
        for x in (-PLAT_W + 0.12, PLAT_W - 0.12):
            B.add(box((x, PLAT_Y - 0.18, 0), (0.14, 0.16, 2 * HALF), bevel=0.02), colour)
        for k in range(7):
            z = -HALF + 0.05 + k * (2 * HALF - 0.1) / 6
            B.add(box((0, PLAT_Y - 0.28, z), (2 * PLAT_W - 0.1, 0.12, 0.1), bevel=0.015), mix(colour, "#000000", 0.15))
    if posts:
        for k in range(7):
            z = -HALF + 0.12 + k * (2 * HALF - 0.24) / 6
            for x in (-PLAT_W + 0.1, PLAT_W - 0.1):
                B.add(cyl((x, -2.0, z), 0.09, PLAT_Y + 1.85, 10),
                      by_y([(0.0, mix(wet, "#000000", 0.3)), (0.45, wet), (0.55, colour), (1.0, colour)], -2.0, PLAT_Y - 0.1))


def water(coll, stage, near, far, radius=160.0, foam_at=(), shore=None, segs=72, first=0.3, growth=1.16, under="#000000"):
    """The water round the platform: a disc of rings, closer together near the middle (the foam round the posts needs
    vertices there), its colour from `near` to `far`, darker under the walkway (its shadow); vertex alpha = foam round
    the posts (`foam_at`: (x, z, radius)) and along a shore (`shore(x, z)` = metres from it). Tundu/Place _WATER moves
    and ripples it by its world position."""
    B = Build(f"{PREFIX[stage]}_Water")
    B.ao = 0.0
    radii = []
    r = first
    while r < radius:
        radii.append(r)
        r *= growth
    radii.append(radius)

    def make(bm):
        centre = bm.verts.new(U(0, 0, 0))
        rows = [[bm.verts.new(U(math.sin(2 * math.pi * i / segs) * r, 0.0, math.cos(2 * math.pi * i / segs) * r)) for i in range(segs)]
                for r in radii]
        faces = [bm.faces.new((centre, rows[0][i], rows[0][(i + 1) % segs])) for i in range(segs)]
        for j in range(len(rows) - 1):
            for i in range(segs):
                faces.append(bm.faces.new((rows[j][i], rows[j + 1][i], rows[j + 1][(i + 1) % segs], rows[j][(i + 1) % segs])))
        _orient(bm, faces, Vector((0, 0, 1)))

    def colour(p, n):
        q = ba.UP(p)
        r = math.hypot(q.x, q.z)
        t = min(1.0, r / (radius * 0.6)) ** 0.6
        c = mix(near, far, t + 0.06 * noise(q * 0.08))
        # the walkway's shadow, soft at its edges
        sx = max(0.0, abs(q.x) - PLAT_W + 0.2) / 0.9
        sz = max(0.0, abs(q.z) - HALF + 0.2) / 0.9
        return mix(c, under, 0.35 * max(0.0, 1.0 - math.hypot(sx, sz)))
    B.add(make, colour)
    obj = B.to_object(coll)
    obj["water"] = 1
    # foam into the vertex alpha: round the posts, along a shore line (x < shore)
    col = obj.data.color_attributes["Col"]
    for poly in obj.data.polygons:
        for li in poly.loop_indices:
            v = obj.data.vertices[obj.data.loops[li].vertex_index].co
            q = ba.UP(v)
            foam = 0.0
            for (fx, fz, fr) in foam_at:
                d = math.hypot(q.x - fx, q.z - fz)
                foam = max(foam, max(0.0, 1.0 - d / fr) ** 1.5)
            if shore is not None:
                foam = max(foam, max(0.0, 1.0 - abs(shore(q.x, q.z)) / 2.5) * 0.8)
            c = col.data[li].color
            col.data[li].color = (c[0], c[1], c[2], min(1.0, foam))
    return obj


def sky(coll, name, colour_of, discs=(), segs=48, rings=24, radius=380.0):
    """A dome round the camera, its colours painted at the vertices (Tundu/Place _SKY: unlit, at the far plane), with
    discs in it: the sun, the moon ((direction, angular radius in degrees, colour)), each a core and a glow round it
    that fades into the dome's own colour, drawn a hair in front of the dome (uv0.x = 1)."""
    B = Build(name)
    B.ao = 0.0

    def make(bm):
        geom = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius)
        for f in bm.faces:
            f.normal_update()
            f.normal_flip()
    B.add(make, lambda p, n: colour_of(UP(p).normalized()), glow=1.0)
    for d, ang, col in discs:
        d = Vector(d).normalized()
        dist = radius * 0.95
        u = d.cross(Vector((0, 1, 0))).normalized()
        v = u.cross(d).normalized()
        r_core = math.tan(math.radians(ang)) * dist
        r_glow = r_core * 3.2

        def disc(bm, d=d, u=u, v=v, r_core=r_core, r_glow=r_glow, dist=dist, n=36):
            c = d * dist
            centre = bm.verts.new(U(*c))
            core = [bm.verts.new(U(*(c + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * r_core))) for k in range(n)]
            outer = [bm.verts.new(U(*(c + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * r_glow))) for k in range(n)]
            faces = [bm.faces.new((centre, core[k], core[(k + 1) % n])) for k in range(n)]
            faces += [bm.faces.new((core[k], outer[k], outer[(k + 1) % n], core[(k + 1) % n])) for k in range(n)]
            _orient(bm, faces, U(*(-d)) - U(0, 0, 0))

        def disc_colour(p, nrm, d=d, ang=ang, col=col):
            q = UP(p).normalized()
            a = math.degrees(math.acos(max(-1.0, min(1.0, q.dot(d)))))
            if a <= ang * 1.05:
                return kit.rgb(col)
            return mix(mix(col, colour_of(q), 0.45), colour_of(q), min(1.0, (a - ang) / (ang * 2.0)))
        B.add(disc, disc_colour, sway=1.0, glow=1.0)
    obj = B.to_object(coll)
    obj["sky"] = 1
    return obj


def post_foam():
    """Foam spots round every post of the supports."""
    spots = []
    for k in range(7):
        z = -HALF + 0.12 + k * (2 * HALF - 0.24) / 6
        for x in (-PLAT_W + 0.1, PLAT_W - 0.1):
            spots.append((x, z, 0.9))
    return spots


def crowd_stand(B, stage, x0, z0, length, rows, yaw, colour, trim, step=0.42, rise=0.36, base_y=0.0):
    """A wooden stand of `rows` benches facing `yaw` (degrees, 0 = toward +z), `length` long round (x0, z0); seats for the
    crowd on every bench."""
    a = math.radians(yaw)
    fwd = Vector((math.sin(a), 0, math.cos(a)))
    side = Vector((fwd.z, 0, -fwd.x))
    for r in range(rows):
        back = -fwd * (r * step)
        y = base_y + 0.45 + r * rise
        c = Vector((x0, 0, z0)) + back
        B.add(box((c.x, y - 0.06, c.z), (length, 0.12, 0.32), yaw=yaw, bevel=0.02), colour if r % 2 == 0 else mix(colour, "#FFFFFF", 0.1))
        riser = c - fwd * 0.1
        B.add(box((riser.x, (y + base_y) * 0.5 - 0.08, riser.z), (length, y - base_y - 0.1, 0.06), yaw=yaw), mix(colour, "#000000", 0.25))
        n = int(length / 0.55)
        for k in range(n):
            s = (k - (n - 1) / 2) * 0.55
            p = c + side * s
            seat(stage, p.x, y, p.z, yaw)
    # the frame at its ends
    for s in (-1, 1):
        e = Vector((x0, 0, z0)) + side * (s * length * 0.5)
        top = base_y + 0.45 + (rows - 1) * rise
        B.add(box((e.x - fwd.x * rows * step * 0.5, (top + base_y) * 0.5, e.z - fwd.z * rows * step * 0.5),
                  (0.12, top - base_y + 0.2, rows * step + 0.3), yaw=yaw, bevel=0.02), trim)


def pennant_line(B, a, b, colours, drop=0.3, n=14):
    """A line of little flags between a and b (Unity), hanging."""
    pts = sag(a, b, drop, n)
    B.add(rope(pts, 0.012, 4), "#4A3A2A")
    for i in range(1, n):
        q, nxt = pts[i], pts[i + 1]
        along = (nxt - q).normalized()
        B.add(prism([(-0.14, 0.0), (0.14, 0.0), (0.0, -0.3)], q, along, Vector((0, 1, 0)), 0.006, facing=(0, 0, -1), back=True),
              colours[i % len(colours)])


def banner(B, top, w, h, colour, emblem=None, emblem_colour="#FFC93C", facing=(0, 0, -1)):
    """A hanging banner (Unity point `top` its top's middle) with a pointed foot and an emblem."""
    f = Vector(facing)
    sx = Vector((1, 0, 0)) if abs(f.x) < 0.9 else Vector((0, 0, 1))
    outline = [(-w, 0.0), (w, 0.0), (w, -h), (0.0, -h - w * 0.6), (-w, -h)]
    B.add(prism(outline, Vector(top), sx, Vector((0, 1, 0)), 0.02, facing=facing, back=True), colour)
    B.add(cyl((top[0] - sx.x * (w + 0.1), top[1] + 0.02, top[2] - sx.z * (w + 0.1)), 0.03, 2 * w + 0.2, 6, axis=tuple(sx)), "#6A4026")
    if emblem == "star":
        B.add(prism(star(w * 0.55, w * 0.24), Vector(top) - Vector((0, h * 0.45, 0)) + f * 0.012, sx, Vector((0, 1, 0)), 0.01, facing=facing),
              emblem_colour)
    elif emblem == "sun":
        B.add(prism(star(w * 0.55, w * 0.34, n=8), Vector(top) - Vector((0, h * 0.45, 0)) + f * 0.012, sx, Vector((0, 1, 0)), 0.01,
                    facing=facing), emblem_colour)


def cypress(B, x, z, h, y0=0.0, colour="#2E6A3C"):
    B.add(cyl((x, y0, z), 0.12, h * 0.2, 6), "#5A3A26")
    B.add(blob(U(x, y0 + h * 0.55, z), (h * 0.13, h * 0.13, h * 0.42), seed=int(x * 7 + z * 3), amp=0.1, subdiv=2),
          by_y([(0.0, mix(colour, "#000000", 0.25)), (0.7, colour), (1.0, mix(colour, "#FFF6C8", 0.25))], y0 + h * 0.15, y0 + h),
          sphere=(U(x, y0 + h * 0.55, z), 0.6))


def round_tree(B, x, z, h, y0=0.0, colour="#5DB04E", seed=0):
    B.add(cyl((x, y0, z), 0.16, h * 0.45, 7), "#6B4A32")
    c = U(x, y0 + h * 0.62, z)
    B.add(blob(c, (h * 0.38, h * 0.38, h * 0.34), seed=seed, amp=0.12, subdiv=2),
          by_y([(0.0, mix(colour, "#1E3A28", 0.45)), (0.6, colour), (1.0, mix(colour, "#FFF6C8", 0.3))], y0 + h * 0.3, y0 + h),
          sphere=(c, 0.7))


def palm(B, x, z, h, y0=0.0, lean=0.2, seed=0):
    rnd = random.Random(seed)
    top = Vector((x + lean * h, y0 + h, z))
    pts = [Vector((x, y0, z)), Vector((x + lean * h * 0.3, y0 + h * 0.5, z)), top]
    B.add(rope(pts, 0.11, 8), by_y([(0.0, "#7A5A3A"), (1.0, "#A07A50")], y0, y0 + h))
    for k in range(7):
        a = 2 * math.pi * k / 7 + rnd.uniform(-0.2, 0.2)
        d = Vector((math.sin(a), 0, math.cos(a)))
        tip = top + d * h * 0.42 + Vector((0, -h * 0.18, 0))
        mid = top + d * h * 0.25 + Vector((0, h * 0.04, 0))
        B.add(rope([top, mid, tip], 0.07, 4), by_y([(0.0, "#2E7A3C"), (1.0, "#6FC04E")], top.y - h * 0.2, top.y + h * 0.05))


def lantern(B, x, z, h, y0, light="#FFC27A"):
    B.add(cyl((x, y0, z), 0.04, h, 6), "#3A3048")
    B.add(box((x, y0 + h + 0.12, z), (0.16, 0.22, 0.16), bevel=0.02), "#3A3048")
    B.add(box((x, y0 + h + 0.12, z), (0.12, 0.17, 0.12)), light, glow=1.0)


def halo(G, x, y, z, r, colour):
    """A soft glow round a lamp for Tundu/ArenaGlow: a ball whose normals point out from its middle. The shader draws the
    near side only and fades it where it turns from the eye, so it reads as a soft round glow from every camera (a flat
    disc, as Superboks!'s tiny bulbs have, faded the same everywhere: a hard octagon face on, a streak side on)."""
    G.add(ba.ball((x, y, z), r, segs=12, rings=8), colour, sphere=(U(x, y, z), 1.0))


# ------------------------------------------------------------------------------------------------- the lake

LAKE_WOOD = ["#C9925A", "#B98450", "#D2A06A", "#BD8A55", "#C48E5C"]
LAKE_SUN = (0.5, 0.62, -0.6)      # the morning sun: high, behind the camera on the right (SwordWorld's light matches)


def rowboat(B, x, z, yaw, colour, trim):
    """A little rowboat (its own frame: bow toward +z), oars shipped."""
    start = B.parts
    def hull_make(bm):
        n = 8
        rings = []
        for k in range(n + 1):
            u = -1.0 + 2.0 * k / n
            w = 0.62 * max(0.08, 1.0 - abs(u) ** 2.2) if u > 0 else 0.62 * (1.0 - 0.35 * abs(u) ** 2)
            top = 0.38 + 0.12 * u * u
            pts = [(-w, top), (-w * 0.8, 0.0), (0.0, -0.12), (w * 0.8, 0.0), (w, top)]
            rings.append([bm.verts.new(U(px, py, u * 1.5)) for px, py in pts])
        faces = []
        for k in range(n):
            for j in range(4):
                faces.append(bm.faces.new((rings[k][j], rings[k][j + 1], rings[k + 1][j + 1], rings[k + 1][j])))
        for f in faces:
            f.normal_update()
            c = f.calc_center_median()
            _orient(bm, [f], Vector((c.x, 0.0, c.z - 0.4)))
    def inside_make(bm):
        # its inside (seen from above): the same shell a little smaller, facing in, bare wood
        n = 8
        rings = []
        for k in range(n + 1):
            u = -1.0 + 2.0 * k / n
            w = 0.62 * max(0.08, 1.0 - abs(u) ** 2.2) if u > 0 else 0.62 * (1.0 - 0.35 * abs(u) ** 2)
            top = 0.38 + 0.12 * u * u
            pts = [(-w, top), (-w * 0.8, 0.0), (0.0, -0.12), (w * 0.8, 0.0), (w, top)]
            rings.append([bm.verts.new(U(px * 0.88, py + 0.02, u * 1.5 * 0.97)) for px, py in pts])
        faces = [bm.faces.new((rings[k][j], rings[k][j + 1], rings[k + 1][j + 1], rings[k + 1][j])) for k in range(n) for j in range(4)]
        for f in faces:
            f.normal_update()
            c = f.calc_center_median()
            _orient(bm, [f], -Vector((c.x, 0.0, c.z - 0.4)))
    B.add(hull_make, lambda p, n: kit.rgb(trim if UP(p).y > 0.3 else colour))
    B.add(inside_make, "#B98450")
    B.add(box((0, 0.2, 0.0), (1.1, 0.05, 0.25)), "#A87A50")
    B.add(box((0, 0.2, -0.8), (0.9, 0.05, 0.22)), "#A87A50")
    for s in (-1, 1):
        B.add(cyl((s * 0.5, 0.34, -0.9), 0.025, 1.6, 5, axis=(s * 0.12, 0.05, 1)), "#C9A26B")
    B.transform(place_matrix(x, z, yaw), start)


def swan(B, x, z, yaw, size=1.0):
    """A swan on the water (its own frame: facing +z): a white body, an S of a neck, an orange beak."""
    start = B.parts
    s = size
    B.add(blob(U(0, 0.12 * s, 0), (0.2 * s, 0.34 * s, 0.17 * s), seed=2, amp=0.06, subdiv=2, flat_bottom=U(0, 0.0, 0).z), "#FBFBFF")
    B.add(blob(U(0, 0.24 * s, -0.26 * s), (0.12 * s, 0.14 * s, 0.1 * s), seed=3, amp=0.08, subdiv=1), "#F4F4FA")
    B.add(kit.tube([U(0, 0.2 * s, 0.22 * s), U(0, 0.42 * s, 0.28 * s), U(0, 0.58 * s, 0.2 * s), U(0, 0.66 * s, 0.26 * s)], 0.045 * s, segs=6, sub=3, cap=True),
          "#FBFBFF")
    B.add(ball((0, 0.67 * s, 0.29 * s), (0.055 * s, 0.05 * s, 0.07 * s)), "#FBFBFF")
    B.add(cyl((0, 0.66 * s, 0.33 * s), 0.024 * s, 0.09 * s, 6, r_top=0.006, axis=(0, -0.2, 1)), "#FF8A2E")
    for sx in (-1, 1):
        B.add(ball((sx * 0.045 * s, 0.69 * s, 0.31 * s), 0.012 * s, segs=6, rings=4), "#1E1A2C")
    B.transform(place_matrix(x, z, yaw), start)


def lake(coll):
    """The lake on a summer morning: the jetty (honey-coloured planks on posts), lanterns and pennants, a stand of
    villagers on the left shore, the castle on its rocky hill behind on the left, cypresses and olive trees, a white
    village with red roofs on the right, the mountains far."""
    rnd = random.Random(11)
    objs = [platform(coll, "lake", LAKE_WOOD)]
    B = FastBuild("Lake_Set")
    B.ao = 1.0
    supports(B, "#8A5A36", "#3A4A4A")
    # lanterns along both sides, pennant lines between flag poles at the ends
    for z in (-2.2, 0.0, 2.2):
        for x in (-PLAT_W - 0.08, PLAT_W + 0.08):
            lantern(B, x, z, 0.62, PLAT_Y - 0.05)
    flags = ["#E8403A", "#FFC93C", "#2E6FE8", "#F4F2F8", "#3E9A4E"]
    for zc in (HALF + 0.6, -HALF - 0.6):
        for x in (-PLAT_W - 0.4, PLAT_W + 0.4):
            B.add(cyl((x, -1.0, zc), 0.08, 5.6, 8), by_y([(0.0, "#3A4A4A"), (0.2, "#8A5A36"), (1.0, "#A87A50")], -1.0, 4.6))
            B.add(ball((x, 4.65, zc), 0.12), "#FFC93C")
        pennant_line(B, (-PLAT_W - 0.4, 4.2, zc), (PLAT_W + 0.4, 4.2, zc), flags, drop=0.35)
    # the shore on the left: a grassy bank with a sandy edge, the stand of villagers, boats pulled up, reeds
    def bank(p, n):
        q = ba.UP(p)
        nn = Vector((-n.x, n.z, -n.y))
        g = mix("#5DB04E", "#7CC85A", 0.5 + 0.5 * noise(q * 0.3))
        sand = max(0.0, min(1.0, (0.6 - q.y) / 0.5))
        return mix(g, "#E8D2A0", sand * (0.4 + 0.6 * max(0.0, nn.y)))
    B.add(blob(U(-16.0, -3.2, 6.0), (9.0, 26.0, 4.2), seed=3, amp=0.08, subdiv=4, flat_bottom=U(0, -1.0, 0).z), bank, up=0.6)
    crowd_stand(B, "lake", -8.2, 0.6, 7.6, 4, 90.0, "#B98450", "#8A5A36", base_y=0.35)
    B.add(box((-8.9, 0.2, 0.6), (2.4, 0.4, 8.4), bevel=0.05), "#8A5A36")
    # a striped canopy over the villagers' stand on four poles, pennants along its front edge
    for zz in (-3.3, 4.5):
        for xx in (-7.9, -10.1):
            B.add(cyl((xx, 0.35, zz), 0.06, 3.3, 8), "#F4F2F8")
    for k in range(8):
        z0 = -3.3 + k * 7.8 / 8
        B.add(box((-9.0, 3.72 - 0.0, z0 + 7.8 / 16), (2.7, 0.06, 7.8 / 8), pitch=0.0, roll=-8.0), "#E8403A" if k % 2 == 0 else "#F4F2F8")
    pennant_line(B, (-7.65, 3.55, -3.3), (-7.65, 3.55, 4.5), flags, drop=0.15, n=12)
    # a boathouse on the shore further along, a rowboat tied to a buoy, three swans on the water
    B.add(box((-8.6, 1.3, -11.0), (3.4, 2.2, 3.0), yaw=8, bevel=0.06), noisy("#C9925A", "#A87A50", 1.0, seed=4))
    B.add(prism([(-2.0, 0.0), (2.0, 0.0), (0.0, 1.3)], Vector((-8.6, 2.4, -12.6)), Vector((1, 0, 0)), Vector((0, 1, 0)), 3.2,
                facing=(0, 0, 1)), "#2E6FE8")
    B.add(box((-7.1, 0.9, -11.2), (0.06, 1.4, 1.6), yaw=8), "#3A2A20")
    B.add(ball((4.2, 0.05, 6.5), (0.22, 0.18, 0.22)), "#E8403A")
    rowboat(B, 5.0, 7.6, 40.0, "#F4F2F8", "#2E6FE8")
    for k, (sx, sz, yaw) in enumerate(((3.6, 2.4, -60.0), (4.4, 3.4, -50.0), (-3.4, 9.0, 120.0))):
        swan(B, sx, sz, yaw, 0.85 if k == 1 else 1.0)
    # two more pulled up on the sand, bows toward the water
    rowboat(B, -7.4, -6.5, 70.0, "#2E6FE8", "#F4F2F8")
    rowboat(B, -8.0, 8.8, 110.0, "#E8403A", "#F4F2F8")
    for k in range(40):
        x = rnd.uniform(-7.2, -5.8)
        z = rnd.uniform(-14, 18)
        if -4 < z < 6:
            continue
        h = rnd.uniform(0.6, 1.2)
        B.add(cyl((x, -0.2, z), 0.02, h, 4, r_top=0.005), "#7CA84A")
    # lily pads near the jetty
    for k in range(18):
        x = rnd.choice((-1, 1)) * rnd.uniform(2.0, 6.0)
        z = rnd.uniform(-6, 8)
        B.add(prism(circle(rnd.uniform(0.18, 0.32), 14), Vector((x, 0.02, z)), Vector((1, 0, 0)), Vector((0, 0, 1)), 0.01, facing=(0, 1, 0)),
              "#4E9A44")
        if k % 4 == 0:
            B.add(ball((x + 0.06, 0.06, z), (0.07, 0.05, 0.07)), "#FF9AC4")
    # trees along the left shore (cypresses and round olive trees)
    for k in range(9):
        z = -10 + k * 3.4 + rnd.uniform(-0.8, 0.8)
        x = -11.5 - rnd.uniform(0, 3)
        if k % 2:
            cypress(B, x, z, rnd.uniform(4.5, 6.5), y0=0.6)
        else:
            round_tree(B, x, z, rnd.uniform(2.8, 3.8), y0=0.6, colour="#7A9A4E", seed=k)
    objs.append(B.to_object(coll))
    objs.append(lake_far(coll))
    objs.append(water(coll, "lake", "#5FD3D8", "#2A8AC0", foam_at=post_foam(), shore=lambda x, z: x + 6.0))
    objs.append(sky(coll, "Lake_Sky", lake_sky_colour, discs=[(LAKE_SUN, 2.0, "#FFFBEA")]))
    # a summer morning: the lanterns are out (no glow)
    return objs


def castle(B, cx, cz, y0, scale=1.0, stone="#D9CBB0", roof="#D9483E", flag="#E8403A", lit=0.0):
    """A storybook castle: a curtain wall with battlements, round towers with conical roofs at its corners, a keep, a gate
    (Unity: its front faces -z, toward the platform)."""
    s = scale
    wall_c = noisy(stone, mix(stone, "#8A7A60", 0.6), 0.9, seed=cx)
    w, d = 9.0 * s, 6.0 * s
    B.add(box((cx, y0 + 2.2 * s, cz), (w, 4.4 * s, d), bevel=0.08 * s), wall_c)
    for k in range(int(w / (0.9 * s))):
        x = cx - w / 2 + (k + 0.5) * 0.9 * s
        B.add(box((x, y0 + 4.65 * s, cz - d / 2 + 0.25 * s), (0.5 * s, 0.5 * s, 0.4 * s)), wall_c)
    for sx in (-1, 1):
        for sz in (-1, 1):
            tx, tz = cx + sx * w / 2, cz + sz * d / 2
            B.add(cyl((tx, y0, tz), 1.25 * s, 6.4 * s, 16), wall_c)
            B.add(cyl((tx, y0 + 6.4 * s, tz), 1.45 * s, 0.4 * s, 16), mix(stone, "#FFFFFF", 0.15))
            B.add(cyl((tx, y0 + 6.8 * s, tz), 1.5 * s, 2.6 * s, 16, r_top=0.02), by_y([(0.0, mix(roof, "#000000", 0.2)), (1.0, roof)], y0 + 6.8 * s, y0 + 9.4 * s))
            B.add(cyl((tx, y0 + 9.4 * s, tz), 0.03 * s, 1.0 * s, 4), "#3A3048")
            B.add(prism([(0.0, 0.0), (0.6 * s, -0.18 * s), (0.0, -0.36 * s)], Vector((tx, y0 + 10.3 * s, tz)), Vector((1, 0, 0)),
                        Vector((0, 1, 0)), 0.02, facing=(0, 0, -1), back=True), flag)
            # windows
            for k in range(2):
                wy = y0 + (2.5 + k * 2.0) * s
                B.add(box((tx, wy, tz - 1.24 * s), (0.28 * s, 0.6 * s, 0.06)), "#FFC27A" if lit > 0 else "#3A3048", glow=lit)
    # the keep
    B.add(box((cx, y0 + 4.5 * s, cz + 0.5 * s), (4.0 * s, 9.0 * s, 3.6 * s), bevel=0.08 * s), wall_c)
    B.add(cyl((cx, y0 + 9.0 * s, cz + 0.5 * s), 2.8 * s, 2.8 * s, 4, r_top=0.02), by_y([(0.0, mix(roof, "#000000", 0.2)), (1.0, roof)], y0 + 9 * s, y0 + 11.8 * s))
    for k in range(3):
        B.add(box((cx - 1.0 * s + k * s, y0 + 6.0 * s, cz - 1.31 * s), (0.4 * s, 0.8 * s, 0.06)), "#FFC27A" if lit > 0 else "#3A3048", glow=lit)
    # the gate
    B.add(prism(ba.arch(1.1 * s, 2.4 * s), Vector((cx, y0, cz - d / 2 - 0.02)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.04,
                facing=(0, 0, -1)), "#3A2A20" if lit == 0 else "#FFB060", glow=lit * 0.8)


def lake_far(coll):
    """The castle on its rocky hill (left), the white village (right), the hills and the mountains round the lake."""
    rnd = random.Random(13)
    B = FastBuild("Lake_Far")
    B.ao = 4.0

    def rock_grass(p, n):
        q = ba.UP(p)
        nn = Vector((-n.x, n.z, -n.y))
        rock = mix("#A89A88", "#C9BBA6", 0.5 + 0.5 * noise(q * 0.2))
        return mix(rock, "#6FAE4E", max(0.0, min(1.0, (nn.y - 0.55) * 3.0)))
    B.add(rock_shape(U(-15, -1.5, 74), (17, 13, 6.0), seed=5, jag=0.16, subdiv=3), rock_grass)
    castle(B, -15, 76, 3.6, scale=1.2)
    # the hills round the lake, green, olive trees and cypresses dotted on them
    for k in range(16):
        a = math.radians(rnd.uniform(-120, 120))
        r = rnd.uniform(55, 95)
        x, z = math.sin(a) * r, math.cos(a) * r
        if z < 10:
            continue
        h = rnd.uniform(8, 20)
        B.add(blob(U(x, -2.0, z), (h * 1.8, h * 1.6, h), seed=20 + k, amp=0.1, subdiv=2, flat_bottom=U(0, -1.0, 0).z),
              by_y([(0.0, "#4E8A44"), (0.6, "#6FAE4E"), (1.0, "#9ACB6A")], -1.0, h))
    # the white village on the right shore: little houses with red roofs climbing the slope
    for k in range(26):
        x = rnd.uniform(18, 34)
        z = rnd.uniform(26, 50)
        y = (x - 18) * 0.35 + 0.5
        w, d, h = rnd.uniform(1.6, 2.6), rnd.uniform(1.6, 2.4), rnd.uniform(1.4, 2.2)
        yaw = rnd.uniform(-20, 20)
        B.add(box((x, y + h / 2, z), (w, h, d), yaw=yaw, bevel=0.06), "#F4F0E6")
        B.add(prism([(-w * 0.62, 0), (w * 0.62, 0), (0, w * 0.45)], Vector((x, y + h, z - d * 0.55)), Vector((1, 0, 0)), Vector((0, 1, 0)), d * 1.1,
                    facing=(0, 0, 1)), "#D9483E")
        B.add(box((x, y + h * 0.45, z - d / 2 - 0.01), (0.3, 0.45, 0.04)), "#6A8AB0")
    B.add(blob(U(26, -3, 38), (16, 12, 7), seed=41, amp=0.1, subdiv=2, flat_bottom=U(0, -1.0, 0).z), by_y([(0.0, "#5A9A4C"), (1.0, "#8AC06A")], -1, 7))
    # the mountains far behind: blue-grey, snow on their tops
    for k in range(14):
        a = math.radians(rnd.uniform(-70, 70))
        r = rnd.uniform(150, 210)
        x, z = math.sin(a) * r, math.cos(a) * r
        h = rnd.uniform(26, 40)

        def peak(p, n, top=h):
            q = ba.UP(p)
            t = (q.y + 6) / (top * 1.05)
            snow = t > 0.7 - 0.1 * noise(q * 0.05)
            return mix(mix("#7C8EB0", "#9AA8C8", 0.5 + 0.5 * noise(q * 0.04)), "#F4F8FF", 1.0 if snow else 0.0)
        B.add(rock_shape(U(x, -6 + h * 0.45, z), (h * 1.3, h * 0.9, h * 0.6), seed=60 + k, jag=0.2, subdiv=2), peak)
    return B.to_object(coll)


def lake_sky_colour(d):
    up = max(0.0, d.y)
    c = ramp([(0.0, "#FFF2D6"), (0.08, "#CDEBFF"), (0.35, "#8CCBFF"), (1.0, "#4C9BE8")], up ** 0.75)
    k = max(0.0, d.dot(Vector(LAKE_SUN).normalized()))
    c = mix(c, "#FFFBEA", k ** 40 * 0.95 + k ** 6 * 0.25)
    # soft clouds painted in a band above the horizon
    if 0.05 < d.y < 0.4:
        cl = 0.5 + 0.5 * noise(Vector((d.x * 3.0, d.y * 9.0, d.z * 3.0)))
        c = mix(c, "#FFFFFF", max(0.0, cl - 0.55) * 1.8 * (1 - abs(d.y - 0.2) / 0.2))
    if d.y < 0:
        c = mix(c, "#9ADCE8", min(1.0, -d.y * 4))
    return c


# ------------------------------------------------------------------------------------------------- the ship

SHIP_WOOD = ["#8A5A36", "#7A4E2E", "#94643E", "#6E4628"]
SHIP_SUN = (-0.3, 0.07, 1.0)      # the sun going down ahead, a little left: the opponent against the sunset


def place_matrix(x, z, yaw):
    """Blender matrix for a thing built in its own frame (Unity units) turned `yaw` degrees and put at (x, 0, z)."""
    return Matrix.Translation(U(x, 0, z)) @ Matrix.Rotation(math.radians(-yaw), 4, "Z")


def place_point(p, x, z, yaw):
    a = math.radians(yaw)
    return (p[0] * math.cos(a) + p[2] * math.sin(a) + x, p[1], -p[0] * math.sin(a) + p[2] * math.cos(a) + z)


def sail(c, w, h, bulge, brace=0.0, segs=(6, 4)):
    """A square sail hanging from its yard at c (Unity), w wide, h deep, bellied `bulge` m forward (+z), the yard turned
    `brace` degrees round the mast; both faces (it's seen from both sides)."""
    def make(bm):
        nx, ny = segs
        a = math.radians(brace)
        rows = []
        for j in range(ny + 1):
            row = []
            for i in range(nx + 1):
                s, t = i / nx, j / ny
                x = (s - 0.5) * w * (1 - 0.12 * t)
                y = -t * h
                z = bulge * math.sin(math.pi * s) * math.sin(math.pi * (0.15 + 0.85 * t))
                p = (c[0] + x * math.cos(a) + z * math.sin(a), c[1] + y, c[2] - x * math.sin(a) + z * math.cos(a))
                row.append(p)
            rows.append(row)
        for side in (1, -1):
            vs = [[bm.verts.new(U(*p)) for p in row] for row in rows]
            faces = []
            for j in range(ny):
                for i in range(nx):
                    q = (vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i])
                    faces.append(bm.faces.new(q if side > 0 else tuple(reversed(q))))
    return make


def ship_hull(B, length, beam, wood, stripe, below, sail_colour, flag, crew=None, lit=0.0, bow_colour="#FFC93C", brace=0.0):
    """A pirate ship in its own frame (Unity units): its bow toward +z, its middle at the origin, the waterline at y 0;
    chunky toy proportions (short masts, a big round stern castle). `crew` gets the deck's places along both rails."""
    L, W = length, beam
    KEEL = 1.1
    n, m = 18, 7

    def width(u):           # u: -1 the stern .. 1 the bow
        return W * max(0.05, 1.0 - u ** 2.4) if u > 0 else W * (1.0 - 0.2 * (-u) ** 3)

    def sheer(u):           # the gunwale's height over the water
        return 1.9 + 0.8 * max(0.0, u) ** 2 + 1.5 * max(0.0, -u) ** 2.5

    def side_x(w, top, y):
        t = max(0.0, min(1.0, (top - y) / (top + KEEL)))
        return w / 2 * max(0.0, 1 - t ** 2.2) ** 0.5

    deck_y = sheer(0.0) - 0.4

    def hull_make(bm):
        rings = []
        for k in range(n + 1):
            u = -1.0 + 2.0 * k / n
            z, w, top = u * L / 2, width(u), sheer(u)
            pts = []
            for j in range(m + 1):
                t = j / m
                pts.append((-w / 2 * (1 - t ** 2.2) ** 0.5, top - t * (top + KEEL)))
            for j in range(m - 1, -1, -1):
                t = j / m
                pts.append((w / 2 * (1 - t ** 2.2) ** 0.5, top - t * (top + KEEL)))
            rings.append([bm.verts.new(U(x, y, z)) for x, y in pts])
        faces = []
        for k in range(n):
            a, b = rings[k], rings[k + 1]
            for j in range(len(a) - 1):
                faces.append(bm.faces.new((a[j], a[j + 1], b[j + 1], b[j])))
        for f in faces:
            f.normal_update()
            c = f.calc_center_median()
            _orient(bm, [f], Vector((c.x, 0.0, c.z - 0.5)))
        stern = bm.faces.new(rings[0])
        _orient(bm, [stern], U(0, 0, -1) - U(0, 0, 0))
        bow = bm.faces.new(rings[-1])
        _orient(bm, [bow], U(0, 0, 1) - U(0, 0, 0))

    def hull_colour(p, nrm):
        q = UP(p)
        c = wood if q.y > 1.05 else mix(wood, "#000000", 0.18)
        if q.y < 0.25:
            c = below
        return mix(c, "#000000", 0.08 * (0.5 + 0.5 * noise(q * 1.7)))
    B.add(hull_make, hull_colour)

    # the bulwarks' inner side (the camera looks down over the far rail) and the deck
    def inner_make(bm):
        rows = []
        for k in range(n + 1):
            u = -1.0 + 2.0 * k / n
            z, w, top = u * L / 2, width(u), sheer(u)
            xa = max(0.02, side_x(w, top, top) - 0.14)
            xb = max(0.02, side_x(w, top, deck_y) - 0.14)
            rows.append([(xa, top, z), (xb, deck_y, z)])
        for s in (-1, 1):
            vs = [[bm.verts.new(U(s * x, y, z)) for x, y, z in row] for row in rows]
            faces = [bm.faces.new((vs[k][0], vs[k][1], vs[k + 1][1], vs[k + 1][0])) for k in range(n)]
            _orient(bm, faces, U(-s, 0, 0) - U(0, 0, 0))
        left = [bm.verts.new(U(-max(0.02, side_x(width(-1.0 + 2.0 * k / n), sheer(-1.0 + 2.0 * k / n), deck_y) - 0.14), deck_y,
                                (-1.0 + 2.0 * k / n) * L / 2)) for k in range(n + 1)]
        right = [bm.verts.new(U(max(0.02, side_x(width(-1.0 + 2.0 * k / n), sheer(-1.0 + 2.0 * k / n), deck_y) - 0.14), deck_y,
                                (-1.0 + 2.0 * k / n) * L / 2)) for k in range(n + 1)]
        faces = [bm.faces.new((left[k], right[k], right[k + 1], left[k + 1])) for k in range(n)]
        _orient(bm, faces, Vector((0, 0, 1)))
    B.add(inner_make, lambda p, nrm: kit.rgb("#B98450") if abs(UP(p).y - deck_y) < 0.02 else mix(wood, "#000000", 0.05))
    # the gold wale along both sides, and the gunwale's cap rail
    for s in (-1, 1):
        pts = []
        for k in range(n + 1):
            u = -1.0 + 2.0 * k / n
            if u > 0.9:
                break
            pts.append((s * (side_x(width(u), sheer(u), 1.05) + 0.02), 1.05, u * L / 2))
        B.add(rope(pts, 0.085, 6), stripe)
    for s in (-1, 1):
        pts = [(s * side_x(width(-1.0 + 2.0 * k / n), sheer(-1.0 + 2.0 * k / n), sheer(-1.0 + 2.0 * k / n)), sheer(-1.0 + 2.0 * k / n) + 0.03,
                (-1.0 + 2.0 * k / n) * L / 2) for k in range(n + 1)]
        B.add(rope(pts, 0.09, 6), stripe)
    # the stern castle: a cabin on the raised stern, lit windows round its back, lanterns at its corners
    sz = -L / 2 * 0.8
    sw = width(-0.8) * 0.82
    top = sheer(-0.8)
    B.add(box((0, top + 0.55, sz + 0.3), (sw, 1.1, L * 0.16), bevel=0.06), mix(wood, "#FFFFFF", 0.08))
    B.add(box((0, top + 1.15, sz + 0.3), (sw + 0.3, 0.12, L * 0.16 + 0.3), bevel=0.03), stripe)
    for k in range(4):
        x = (k - 1.5) * sw / 4.5
        B.add(box((x, top + 0.55, sz + 0.3 - L * 0.08 - 0.01), (0.34, 0.42, 0.06)), "#FFC27A", glow=0.6 + 0.4 * lit)
    for s in (-1, 1):
        lantern(B, s * sw / 2, sz - L * 0.08 + 0.3, 0.7, top + 1.2)
    # the masts: chunky and short (a toy ship), a fighting top on the main, square sails, rigging down to the rails
    masts = ((0.06 * L, 7.4, 5.6), (0.32 * L, 6.2, 4.6), (-0.3 * L, 5.2, 3.8))
    for k, (mz, h, sw_) in enumerate(masts):
        base = deck_y
        B.add(cyl((0, base, mz), 0.2, h, 10, r_top=0.13), "#7A4E2E")
        for j, (yy, ww, hh) in enumerate(((base + h * 0.5, sw_, h * 0.36), (base + h * 0.92, sw_ * 0.74, h * 0.3))):
            b = math.radians(brace)
            half = ww / 2 + 0.3
            B.add(cyl((-half * math.cos(b), yy, mz + half * math.sin(b)), 0.07, 2 * half, 6, axis=(math.cos(b), 0, -math.sin(b))), "#6A4026")
            B.add(sail((0, yy - 0.05, mz), ww, hh, 0.45 + 0.15 * j, brace=brace), noisy(sail_colour, mix(sail_colour, "#B8A890", 0.8), 0.9, seed=k * 3 + j))
        if k == 0:
            B.add(cyl((0, base + h * 0.62, mz), 0.75, 0.22, 12), "#6A4026")
        for s in (-1, 1):
            for j in range(3):
                zz = mz - 0.6 + j * 0.6
                x0 = s * side_x(width(zz / (L / 2)), sheer(zz / (L / 2)), sheer(zz / (L / 2)))
                B.add(rope([(x0, sheer(zz / (L / 2)), zz), (0, base + h * 0.95, mz)], 0.022, 4), "#3A2A20")
    # the flag at the main mast's top: black with a white skull (a pirate's)
    mz, h = masts[0][0], masts[0][1]
    ftop = deck_y + h + 0.9
    B.add(cyl((0, deck_y + h, mz), 0.04, 1.0, 6), "#6A4026")
    B.add(prism([(0.0, 0.0), (1.5, 0.1), (1.6, -0.95), (0.0, -1.0)], Vector((0.05, ftop, mz)), Vector((0, 0, -1)), Vector((0, 1, 0)), 0.02,
                facing=(1, 0, 0), back=True), flag)
    for s in (-1, 1):
        B.add(prism(circle(0.24, 14), Vector((s * 0.035, ftop - 0.42, mz - 0.78)), Vector((0, 0, -1)), Vector((0, 1, 0)), 0.006,
                    facing=(s, 0, 0)), "#F4F2F8")
    # the bowsprit and the figurehead (a gold dolphin's head: a blob)
    bz = L / 2
    B.add(cyl((0, sheer(1.0) - 0.2, bz - 0.6), 0.12, 4.6, 8, r_top=0.06, axis=(0, 0.34, 1)), "#7A4E2E")
    B.add(blob(U(0, sheer(1.0) - 0.45, bz + 0.15), (0.22, 0.42, 0.3), seed=4, amp=0.1, subdiv=2), bow_colour)
    B.add(rope(sag((0, sheer(1.0) + 1.3, bz + 3.4), (0, deck_y + masts[1][1] * 0.9, masts[1][0]), 0.4, 8), 0.025, 4), "#3A2A20")
    # cannons through ports along both sides
    for s in (-1, 1):
        for k in range(5):
            zz = -0.4 * L + k * 0.17 * L
            u = zz / (L / 2)
            y = deck_y - 0.35
            x = s * side_x(width(u), sheer(u), y)
            B.add(box((x, y, zz), (0.1, 0.52, 0.6)), "#B23A3A")
            B.add(box((x + s * 0.03, y, zz), (0.1, 0.4, 0.48), bevel=0.02), "#1E1A2C")
            B.add(cyl((x - s * 0.15, y, zz), 0.12, 0.7, 10, r_top=0.09, axis=(s, 0, 0)), "#2A2A36")
    # barrels and a chest on the deck
    for k, (x, z) in enumerate(((-1.0, 0.18 * L), (0.9, 0.22 * L), (-1.1, -0.1 * L))):
        B.add(cyl((x, deck_y, z), 0.34, 0.8, 12), by_y([(0.0, "#7A4E2E"), (1.0, "#9A6234")], deck_y, deck_y + 0.8))
        for yy in (0.15, 0.6):
            B.add(cyl((x, deck_y + yy, z), 0.355, 0.05, 12), "#4A4A5A")
    B.add(box((0.6, deck_y + 0.3, -0.12 * L), (0.9, 0.6, 0.6), bevel=0.06), "#9A6234")
    B.add(box((0.6, deck_y + 0.62, -0.12 * L), (0.95, 0.12, 0.65), bevel=0.04), stripe)
    if crew is not None:
        for k in range(10):
            zz = -0.3 * L + k * 0.065 * L
            u = zz / (L / 2)
            for s in (-1, 1):
                crew.append((s * (side_x(width(u), sheer(u), deck_y) - 0.5), deck_y, zz, s))
    return deck_y


def floats_pier(B, colour):
    """The pier floats on barrels (no posts at its ends: it's a floating jetty), its stringers and beams over them."""
    supports(B, colour, "#2A3A3A", posts=False)
    for k in range(5):
        z = -HALF + 0.35 + k * (2 * HALF - 0.7) / 4
        for x in (-PLAT_W + 0.35, PLAT_W - 0.35):
            B.add(cyl((x - 0.0, PLAT_Y - 0.62, z - 0.45), 0.36, 0.9, 12, axis=(0, 0, 1)),
                  by_y([(0.0, "#4A3A2A"), (0.4, "#7A4E2E"), (1.0, "#9A6234")], -0.1, PLAT_Y - 0.25))
            for dz in (-0.3, 0.3):
                B.add(cyl((x, PLAT_Y - 0.62, z + dz - 0.03), 0.375, 0.06, 12, axis=(0, 0, 1)), "#3A3A48")


def ship(coll):
    """A floating pier in the pirates' cove at sunset: the pirates' ship anchored behind the opponent, three-quarters on
    (its cannons, its sails, the crew along its rail), a little sloop far off, a rocky island with palms and a hut on the
    left, the sun going down into the sea ahead."""
    rnd = random.Random(17)
    objs = [platform(coll, "ship", SHIP_WOOD)]
    B = FastBuild("Ship_Set")
    B.ao = 1.2
    floats_pier(B, "#6E4628")
    # rope rails along the pier on short posts (its ends open: that's where you fall in)
    for x in (-PLAT_W - 0.05, PLAT_W + 0.05):
        for k in range(7):
            z = -HALF + 0.2 + k * (2 * HALF - 0.4) / 6
            B.add(cyl((x, PLAT_Y - 0.2, z), 0.05, 0.95, 8), "#6E4628")
            B.add(ball((x, PLAT_Y + 0.77, z), 0.07), "#FFC93C")
        B.add(rope(sag((x, PLAT_Y + 0.7, -HALF + 0.2), (x, PLAT_Y + 0.7, HALF - 0.2), 0.12, 16), 0.025, 6), "#C9A26B")
    for z in (-HALF + 0.2, HALF - 0.2):
        for x in (-PLAT_W - 0.05, PLAT_W + 0.05):
            lantern(B, x, z, 0.75, PLAT_Y + 0.75)
    # the pirates' ship
    start = B.parts
    crew = []
    ship_hull(B, 17.0, 5.4, "#4A2C1C", "#FFC93C", "#1E2A2E", "#F4E8D0", "#1E1A2C", crew=crew, brace=45.0)
    SX, SZ, YAW = 5.0, 21.0, 122.0
    B.transform(place_matrix(SX, SZ, YAW), start)
    for x, y, z, s in crew:
        wx, wy, wz = place_point((x, y, z), SX, SZ, YAW)
        face = math.degrees(math.atan2(-wx, -wz))      # toward the pier
        seat("ship", wx, wy, wz, face)
    objs.append(B.to_object(coll))
    objs.append(ship_far(coll))
    foam = [(x, z, 0.8) for x in (-PLAT_W + 0.35, PLAT_W - 0.35) for z in [-HALF + 0.35 + k * (2 * HALF - 0.7) / 4 for k in range(5)]]
    objs.append(water(coll, "ship", "#2E8AA8", "#2A4A86", foam_at=foam, under="#0A1A2A"))
    objs.append(sky(coll, "Ship_Sky", ship_sky_colour, discs=[(SHIP_SUN, 3.2, "#FFF2A0")]))
    G = FastBuild("Ship_Glow")
    for z in (-HALF + 0.2, HALF - 0.2):
        for x in (-PLAT_W - 0.05, PLAT_W + 0.05):
            halo(G, x, PLAT_Y + 1.62, z, 0.32, "#FFD08A")
    objs.append(G.to_object(coll))
    return objs


def ship_far(coll):
    """The cove: a rocky island with palms and a hut on the left, sandbars, a little sloop far off, islands on the
    horizon (silhouettes against the sunset)."""
    rnd = random.Random(19)
    B = FastBuild("Ship_Far")
    B.ao = 4.0

    def island(x, z, s, seed, palms=4, hut=False):
        def rock_sand(p, n):
            q = UP(p)
            nn = Vector((-n.x, n.z, -n.y))
            rock = mix("#8A6A5A", "#A88A6A", 0.5 + 0.5 * noise(q * 0.3))
            if q.y < 0.6:
                return mix("#E8CFA0", rock, max(0.0, (q.y - 0.2) / 0.4))
            return mix(rock, "#5E9A44", max(0.0, min(1.0, (nn.y - 0.55) * 3.0)))
        B.add(rock_shape(U(x, s * 0.25, z), (s * 1.3, s * 1.1, s * 0.55), seed=seed, jag=0.2, subdiv=2, flat_bottom=U(0, -0.3, 0).z), rock_sand)
        B.add(blob(U(x, 0.0, z), (s * 1.7, s * 1.5, 0.45), seed=seed + 1, amp=0.1, subdiv=2), "#E8CFA0")
        for k in range(palms):
            a = 2 * math.pi * k / palms + seed
            palm(B, x + math.cos(a) * s * 0.55, z + math.sin(a) * s * 0.45, rnd.uniform(4.0, 5.5), y0=s * 0.55, lean=rnd.uniform(-0.25, 0.25), seed=seed * 10 + k)
        if hut:
            hx, hz = x + s * 0.2, z - s * 0.3
            B.add(box((hx, s * 0.6 + 0.8, hz), (2.2, 1.6, 1.8), yaw=20, bevel=0.06), "#C9A26B")
            B.add(cyl((hx, s * 0.6 + 1.6, hz), 1.8, 1.4, 8, r_top=0.05), "#D9B86A")
            B.add(box((hx - 0.4, s * 0.6 + 0.6, hz - 0.92), (0.6, 1.0, 0.05), yaw=20), "#5A3A26")
    island(-16.0, 24.0, 4.2, 3, palms=5, hut=True)
    island(-30.0, 46.0, 3.0, 7, palms=3)
    island(26.0, 52.0, 3.4, 11, palms=4)
    # the sloop far off on the right: a small ship in the same toy style
    start = B.parts
    ship_hull(B, 9.0, 3.0, "#2E4A7A", "#F4F2F8", "#14202A", "#FFFFFF", "#2E6FE8")
    B.transform(place_matrix(30.0, 70.0, 250.0), start)
    # islands on the horizon: low silhouettes, violet in the sunset haze
    for k in range(7):
        a = math.radians(rnd.uniform(-80, 80))
        r = rnd.uniform(110, 170)
        x, z = math.sin(a) * r, math.cos(a) * r
        s = rnd.uniform(8, 18)
        B.add(blob(U(x, -1.0, z), (s * 2.2, s * 1.4, s * 0.45), seed=40 + k, amp=0.14, subdiv=2, flat_bottom=U(0, -0.5, 0).z),
              by_y([(0.0, "#5A4A7A"), (1.0, "#7A5A8A")], -0.5, s * 0.45))
    return B.to_object(coll)


def ship_sky_colour(d):
    up = max(0.0, d.y)
    c = ramp([(0.0, "#FFB060"), (0.06, "#FF8A6A"), (0.2, "#D86A9A"), (0.45, "#7A5AB8"), (1.0, "#3A3A7A")], up ** 0.7)
    k = max(0.0, d.dot(Vector(SHIP_SUN).normalized()))
    c = mix(c, "#FFE6A0", k ** 60 * 0.9 + k ** 10 * 0.3)
    if 0.02 < d.y < 0.3:
        cl = 0.5 + 0.5 * noise(Vector((d.x * 4.0, d.y * 12.0, d.z * 4.0)))
        c = mix(c, "#FFC8A0", max(0.0, cl - 0.6) * 1.6 * (1 - abs(d.y - 0.12) / 0.18))
    if d.y < 0:
        c = mix(c, "#E8806A", min(1.0, -d.y * 5))
    return c


# ------------------------------------------------------------------------------------------------- the castle

class Lights:
    """Point lights baked into a part's vertices (the console polish of 2026-11-25): the castle at night was one flat
    navy (Tundu/Place lights everything by the key light and the sky): near a torch the colour turns toward its warm light
    (more where the surface faces it) and the vertex glows a little (uv0.y: the shader keeps it bright at night). Each
    light: (Unity point, reach m, colour, strength)."""

    def __init__(self, lights):
        self.lights = [(Vector(p), r, c, k) for p, r, c, k in lights]

    def amount(self, q, nn=None):
        warm, total = None, 0.0
        for p, r, c, k in self.lights:
            d = (p - q).length
            if d >= r:
                continue
            f = (1.0 - d / r) ** 2 * k
            if nn is not None and d > 1e-4:
                f *= 0.45 + 0.55 * max(0.0, nn.dot((p - q) / d))
            if f > total:
                warm = c
            total += f
        return min(1.0, total), warm

    def colour(self, base):
        def rule(p, n):
            q = UP(p)
            c = base(p, n) if callable(base) else kit.rgb(base)
            k, warm = self.amount(q, UP(n).normalized())
            return mix(c, mix(c, warm, 0.75), min(1.0, k * 1.3)) if warm else c
        return rule

    def glow(self, most=0.42):
        def rule(p):
            k, _ = self.amount(UP(p))
            return most * k
        return rule


def box_grid(c, size, step=0.6):
    """A box whose faces are grids (vertices about `step` apart): baked light needs vertices to land on (Unity centre c,
    size (sx, sy, sz)); each face its own vertices (flat-shaded)."""
    def make(bm):
        cx, cy, cz = c
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        n = lambda length: max(1, int(math.ceil(length / step)))
        # each face: its normal axis and sign, the two axes along it
        for axis, sign in ((0, 1), (0, -1), (1, 1), (1, -1), (2, 1), (2, -1)):
            ua, va = [a for a in (0, 1, 2) if a != axis]
            h = (hx, hy, hz)
            nu, nv = n(2 * h[ua]), n(2 * h[va])
            rows = []
            for j in range(nv + 1):
                row = []
                for i in range(nu + 1):
                    q = [0.0, 0.0, 0.0]
                    q[axis] = sign * h[axis]
                    q[ua] = -h[ua] + 2 * h[ua] * i / nu
                    q[va] = -h[va] + 2 * h[va] * j / nv
                    row.append(bm.verts.new(U(cx + q[0], cy + q[1], cz + q[2])))
                rows.append(row)
            want = [0.0, 0.0, 0.0]
            want[axis] = sign
            wv = U(*want) - U(0, 0, 0)
            faces = []
            for j in range(nv):
                for i in range(nu):
                    faces.append(bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i])))
            _orient(bm, faces, wv)
    return make

CASTLE_STONE = ["#8C98AE", "#7C88A0", "#98A2B8", "#848EA6"]
CASTLE_MOON = (-0.32, 0.185, 0.93)      # the full moon ahead on the left (SwordWorld's moonlight comes from it)


def castle_place(coll):
    """A stone bridge over the castle's moat at night: low parapets with torches, the gatehouse behind the opponent with
    its drawbridge raised (the moat before it is where the bridge ends), the curtain walls with the knights on them, quays
    along the moat with the townsfolk and their houses, the keep and the town's lights behind, the full moon."""
    rnd = random.Random(23)
    gz = 16.0
    torch = "#FFB45A"
    lights = [((s * (PLAT_W + 0.12), PLAT_Y + 1.3, z), 2.9, torch, 0.95) for z in (-2.4, 0.0, 2.4) for s in (-1, 1)]
    lights.append(((0.0, PLAT_Y + 1.6, gz - 1.6), 5.0, "#FFA050", 0.9))
    lights += [((s * (9.0 + k * 5.0), 3.62, gz - 0.2), 3.4, torch, 0.8) for s in (-1, 1) for k in range(3)]
    lights += [((s * 8.0, 3.42, -6.0 + k * 6.0), 3.6, "#FFD08A", 0.75) for s in (-1, 1) for k in range(4)]
    L = Lights(lights)
    objs = [platform(coll, "castle", CASTLE_STONE, stone=True, light=L)]
    B = FastBuild("Castle_Set")
    B.ao = 1.2
    stone = L.colour(noisy("#6E7890", "#5A6278", 1.4, seed=2))
    wall = L.colour(noisy("#5E6884", "#4A5270", 0.8, seed=9))
    glow = L.glow()
    roof = by_y([(0.0, "#3A2E5C"), (1.0, "#5A3E8C")], 6.5, 9.5)
    # the bridge: its sides and piers down into the moat, low parapets with merlons, torches on them (on grids: the
    # torches' light lands on their vertices)
    for s in (-1, 1):
        B.add(box_grid((s * (PLAT_W - 0.1), PLAT_Y - 0.55, 0), (0.25, 0.7, 2 * HALF), step=0.4), stone, glow=glow)
        B.add(box_grid((s * (PLAT_W + 0.12), PLAT_Y + 0.12, 0), (0.24, 0.5, 2 * HALF), step=0.3), stone, glow=glow)
        for k in range(6):
            z = -HALF + 0.45 + k * (2 * HALF - 0.9) / 5
            B.add(box((s * (PLAT_W + 0.12), PLAT_Y + 0.46, z), (0.26, 0.2, 0.4), bevel=0.03), stone, glow=glow)
    for k in range(3):
        B.add(box_grid((0, -1.2, -2.0 + k * 2.0), (2 * PLAT_W + 0.3, 2.6, 0.7), step=0.6), stone, glow=glow)
    for z in (-2.4, 0.0, 2.4):
        for s in (-1, 1):
            x = s * (PLAT_W + 0.12)
            B.add(cyl((x, PLAT_Y + 0.37, z), 0.05, 0.72, 8), "#3A3048")
            B.add(cyl((x, PLAT_Y + 1.05, z), 0.09, 0.16, 8, r_top=0.13), "#5A4A3A")
            B.add(blob(U(x, PLAT_Y + 1.3, z), (0.08, 0.08, 0.15), seed=int(z * 10 + s * 3), amp=0.2, subdiv=2), "#FFB040", glow=1.0)
    # the gatehouse behind the far end: two round towers with pointed roofs, the gate lit inside, the drawbridge raised
    B.add(box_grid((0, 2.75, gz + 1.0), (6.4, 5.5, 3.0), step=0.7), wall, glow=glow)
    for k in range(9):
        B.add(box((-2.8 + k * 0.7, 5.75, gz - 0.35), (0.4, 0.5, 0.4)), wall)
    for s in (-1, 1):
        tx = s * 4.4
        B.add(cyl((tx, -1.0, gz + 0.8), 2.0, 7.5, 18), wall)
        B.add(cyl((tx, 6.5, gz + 0.8), 2.25, 0.45, 18), "#6E7890")
        B.add(cyl((tx, 6.95, gz + 0.8), 2.1, 2.6, 18, r_top=0.03), roof)
        B.add(cyl((tx, 9.5, gz + 0.8), 0.03, 0.9, 4), "#3A3048")
        B.add(prism([(0.0, 0.0), (0.7, -0.2), (0.0, -0.4)], Vector((tx, 10.35, gz + 0.8)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.02,
                    facing=(0, 0, -1), back=True), "#FFC93C")
        for k in range(2):
            B.add(box((tx, 2.3 + k * 2.2, gz + 0.8 - 1.99), (0.36, 0.8, 0.06)), "#FFC27A", glow=1.0)
        banner(B, (s * 2.2, 5.2, gz - 0.52), 0.5, 2.0, "#5A3E8C", emblem="star", emblem_colour="#FFC93C")
    B.add(box_grid((0, PLAT_Y - 0.45, gz - 1.2), (3.6, 0.9, 1.6), step=0.5), stone, glow=glow)
    B.add(prism(ba.arch(1.6, 3.4), Vector((0, PLAT_Y, gz - 0.51)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.04, facing=(0, 0, -1)),
          "#FFB060", glow=0.85)
    B.add(box((0, PLAT_Y + 1.75, gz - 0.75), (3.2, 3.5, 0.22), bevel=0.05), noisy("#7A5034", "#5A3A26", 1.2, seed=5))
    for k in range(7):
        B.add(box((-1.37 + k * 0.457, PLAT_Y + 1.75, gz - 0.87), (0.03, 3.4, 0.02)), "#4A3424")
    for yy in (0.5, 1.75, 3.0):
        B.add(box((0, PLAT_Y + yy, gz - 0.88), (3.25, 0.14, 0.04)), "#3A3A48")
    for sx in (-1, 1):
        B.add(rope([(sx * 1.4, PLAT_Y + 3.3, gz - 0.9), (sx * 1.8, PLAT_Y + 4.4, gz - 0.55)], 0.05, 5), "#2A2A36")
        B.add(ball((sx * 1.4, PLAT_Y + 3.3, gz - 0.9), 0.1), "#3A3A48")
    # the curtain walls left and right: battlements, the knights on the walk behind them, sconces, banners
    for s in (-1, 1):
        B.add(box_grid((s * 15.0, 2.25, gz + 1.5), (17.0, 4.5, 2.4), step=1.0), wall, glow=glow)
        for k in range(24):
            x = s * (6.85 + k * 0.7)
            B.add(box((x, 4.75, gz + 0.5), (0.42, 0.5, 0.4)), wall)
            if k % 2 == 1 and rnd.random() < 0.85:
                seat("castle", x, 4.5, gz + 1.1, 180.0)
        for k in range(3):
            x = s * (9.0 + k * 5.0)
            B.add(box((x, 3.3, gz + 0.27), (0.12, 0.3, 0.1)), "#3A3048")
            B.add(blob(U(x, 3.62, gz + 0.22), (0.1, 0.1, 0.18), seed=k * 7 + s, amp=0.2, subdiv=2), "#FFB040", glow=1.0)
            banner(B, (x + s * 2.5, 4.2, gz + 0.28), 0.45, 1.8, "#5A3E8C" if k % 2 == 0 else "#B23A3A", emblem="sun" if k % 2 else "star",
                   emblem_colour="#FFC93C")
    # the quays along the moat, the townsfolk on them, the houses of the town behind with lit windows
    for s in (-1, 1):
        B.add(box_grid((s * 9.0, 0.15, (gz - 15.0) / 2), (2.4, 2.3, gz + 15.0), step=0.9), stone, glow=glow)
        B.add(box((s * 30.2, 0.65, (gz - 15.0) / 2), (40.0, 1.3, gz + 15.0)), by_y([(0.0, "#1E2A2E"), (1.0, "#2A3E36")], 0.0, 1.3))
        for k in range(22):
            z = -7.0 + k * 0.8
            if rnd.random() < 0.8:
                seat("castle", s * (8.4 + rnd.uniform(-0.1, 0.25)), 1.3, z, -s * 90.0)
        for k in range(4):
            z = -6.0 + k * 6.0
            B.add(cyl((s * 8.0, 1.3, z), 0.05, 2.0, 8), "#2A2A36")
            B.add(box((s * 8.0, 3.42, z), (0.22, 0.3, 0.22), bevel=0.02), "#2A2A36")
            B.add(box((s * 8.0, 3.42, z), (0.16, 0.22, 0.16)), "#FFC27A", glow=1.0)
        for k in range(6):
            z = -8.0 + k * 4.2 + rnd.uniform(-0.6, 0.6)
            x = s * (12.5 + rnd.uniform(0, 1.5))
            h = rnd.uniform(3.2, 4.4)
            B.add(box((x, 1.3 + h / 2, z), (3.6, h, 3.2), bevel=0.05), "#C9C2B0")
            for yy in (1.3 + 0.1, 1.3 + h * 0.5, 1.3 + h - 0.1):
                B.add(box((x - s * 1.82, yy, z), (0.06, 0.14, 3.24)), "#3A2A24")
            for zz in (-0.9, 0.9):
                B.add(box((x - s * 1.82, 1.3 + h * 0.5, z + zz), (0.06, h, 0.12)), "#3A2A24")
                B.add(box((x - s * 1.83, 1.3 + h * 0.72, z + zz * 0.5), (0.05, 0.6, 0.45)), "#FFC27A", glow=1.0)
            B.add(prism([(-1.9, 0.0), (1.9, 0.0), (0.0, 1.8)], Vector((x, 1.3 + h, z - 1.7)), Vector((1, 0, 0)), Vector((0, 1, 0)), 3.4,
                        facing=(0, 0, 1)), "#7A3A3A" if k % 2 else "#5A4A6A")
    objs.append(B.to_object(coll))
    objs.append(castle_far(coll))
    objs.append(water(coll, "castle", "#2A4A7A", "#14224A", foam_at=post_foam(), radius=120.0, under="#0A1020"))
    objs.append(sky(coll, "Castle_Sky", castle_sky_colour, discs=[(CASTLE_MOON, 2.6, "#FFF6DA")]))
    G = FastBuild("Castle_Glow")
    for z in (-2.4, 0.0, 2.4):
        for s in (-1, 1):
            halo(G, s * (PLAT_W + 0.12), PLAT_Y + 1.32, z, 0.3, "#FFB050")
    halo(G, 0, PLAT_Y + 1.9, gz - 1.0, 1.5, "#FFA050")
    for s in (-1, 1):
        for k in range(3):
            halo(G, s * (9.0 + k * 5.0), 3.62, gz + 0.1, 0.4, "#FFB050")
        for k in range(4):
            halo(G, s * 8.0, 3.42, -6.0 + k * 6.0, 0.34, "#FFD08A")
    objs.append(G.to_object(coll))
    return objs


def castle_far(coll):
    """The keep behind the gatehouse (its towers, lit windows), the town on the hills round it, dark hills, mountains."""
    rnd = random.Random(29)
    B = FastBuild("Castle_Far")
    B.ao = 5.0
    wall = noisy("#4E5874", "#3E4664", 0.6, seed=3)
    roof = by_y([(0.0, "#2E2450"), (1.0, "#4A3A7C")], 10.0, 18.0)
    kz = 36.0
    B.add(box((0, 6.0, kz), (12.0, 12.0, 9.0), bevel=0.1), wall)
    B.add(cyl((0, 12.0, kz), 7.6, 5.5, 4, r_top=0.05), roof)
    for sx in (-1, 1):
        for sz in (-1, 1):
            tx, tz = sx * 6.6, kz + sz * 4.4
            B.add(cyl((tx, -1.0, tz), 2.1, 15.0, 14), wall)
            B.add(cyl((tx, 14.0, tz), 2.4, 4.0, 14, r_top=0.04), roof)
            B.add(box((tx, 9.0, tz - 2.05), (0.4, 0.9, 0.06)), "#FFC27A", glow=1.0)
    for k in range(16):
        B.add(box((rnd.uniform(-5, 5), rnd.uniform(2.5, 10.5), kz - 4.52), (0.45, 0.8, 0.06)), "#FFC27A", glow=1.0)
    # the town on the hills, its lit windows
    for k in range(46):
        a = math.radians(rnd.uniform(-80, 80))
        r = rnd.uniform(40, 90)
        x, z = math.sin(a) * r, math.cos(a) * r
        if abs(x) < 16 and z < 50:
            continue
        y = rnd.uniform(0, 6)
        yaw = rnd.uniform(-30, 30)
        B.add(box((x, y + 1.2, z), (2.6, 2.4, 2.2), yaw=yaw), "#3A3A5A")
        B.add(prism([(-1.4, 0.0), (1.4, 0.0), (0.0, 1.1)], Vector((x, y + 2.4, z - 1.15)), Vector((1, 0, 0)), Vector((0, 1, 0)), 2.3,
                    facing=(0, 0, 1)), "#2A2440")
        if rnd.random() < 0.7:
            B.add(box((x, y + 1.3, z - 1.12), (0.45, 0.55, 0.04)), "#FFC27A", glow=1.0)
    for k in range(10):
        a = math.radians(rnd.uniform(-90, 90))
        r = rnd.uniform(60, 110)
        x, z = math.sin(a) * r, math.cos(a) * r
        h = rnd.uniform(8, 16)
        B.add(blob(U(x, -2, z), (h * 2.0, h * 1.6, h), seed=k + 50, amp=0.1, subdiv=2, flat_bottom=U(0, -1, 0).z),
              by_y([(0.0, "#1E2A40"), (1.0, "#2E3E5C")], -1, h))
    for k in range(9):
        a = math.radians(rnd.uniform(-70, 70))
        r = rnd.uniform(150, 210)
        h = rnd.uniform(24, 38)
        B.add(rock_shape(U(math.sin(a) * r, -6 + h * 0.45, math.cos(a) * r), (h * 1.3, h * 0.9, h * 0.6), seed=90 + k, jag=0.2, subdiv=2),
              by_y([(0.0, "#232A4A"), (1.0, "#3A4470")], -6, 30))
    return B.to_object(coll)


def castle_sky_colour(d):
    up = max(0.0, d.y)
    c = ramp([(0.0, "#3A3A7A"), (0.15, "#24285C"), (0.5, "#141A40"), (1.0, "#0A0E26")], up ** 0.8)
    k = max(0.0, d.dot(Vector(CASTLE_MOON).normalized()))
    c = mix(c, "#9AA8E8", k ** 30 * 0.45 + k ** 6 * 0.12)
    # stars
    s = noise(Vector((d.x * 90.0, d.y * 90.0, d.z * 90.0)))
    if s > 0.62 and d.y > 0.08:
        c = mix(c, "#FFFFFF", min(1.0, (s - 0.62) * 6))
    if d.y < 0:
        c = mix(c, "#1E2440", min(1.0, -d.y * 4))
    return c


# ------------------------------------------------------------------------------------------------- the clouds

CLOUD_STONE = ["#C2B4D2", "#B4A6C8", "#CABED8", "#A898BE"]
CLOUDS_SUN = (0.45, 0.07, 0.89)      # the sun setting low on the right, under the Dragon's peak
CLOUD_TOP, CLOUD_MID, CLOUD_LOW = "#FFF6EA", "#FFD0DC", "#AE9AD8"
ISLE_ROCK = ["#5E5480", "#7A6E9E", "#968AB8", "#6A5E8C"]


def cumulus(B, centre, size, seed, puffs=7, flat=0.32, glow=0.1, subdiv=2, stretch=1.0, warm=0.35):
    """A cumulus (the console polish of 2026-11-25; the first clouds were single lumpy balls, faceted on the TV): soft
    puffs heaped round a middle (big low ones, smaller ones up and out), its base pressed flat, its normals turned out from
    its middle (it lights as one soft volume, a silver rim round it); cream on top, pink, lavender underneath, warmer on
    the sun's side."""
    rnd = random.Random(seed)
    cx, cy, cz = centre
    base = cy - size * flat
    balls = [((cx, cy, cz), size * 0.62)]
    for i in range(puffs - 1):
        a = rnd.uniform(0, 2 * math.pi)
        out = rnd.uniform(0.3, 0.9)
        up = rnd.uniform(-0.12, 0.5) * (1.0 - out * 0.55)
        r = size * rnd.uniform(0.3, 0.52) * (1.0 - up * 0.35)
        balls.append(((cx + math.cos(a) * out * size * stretch, cy + up * size, cz + math.sin(a) * out * size * 0.7), r))
    shapes = [(U(*c), (r, r * 0.85, r * 0.8)) for c, r in balls]
    top = cy + size * 0.85
    sun = Vector(CLOUDS_SUN).normalized()

    def colour(p, n):
        q = UP(p)
        t = max(0.0, min(1.0, (q.y - base) / max(0.01, top - base)))
        c = ramp([(0.0, CLOUD_LOW), (0.32, CLOUD_MID), (0.75, CLOUD_TOP), (1.0, "#FFFFFF")], t)
        k = max(0.0, UP(n).normalized().dot(sun))
        return mix(c, "#FFDDB0", k * warm)
    middle = U(cx, cy - size * 0.15, cz)
    for i, (c, rr) in enumerate(shapes):
        others = [o for j, o in enumerate(shapes) if j != i]
        B.add(blob(c, rr, seed * 13 + i, 0.06, subdiv, flat_bottom=base, others=others), colour, glow=glow, sphere=(middle, 0.8))


def isle_underside(rx, rz, depth, segs=16, rings=7, seed=0, y0=0.0, cx=0.0, cz=0.0):
    """A floating island's rock: a ring of jagged lips at its top tapering in steps to a point below (Unity centre (cx,
    y0, cz), half sizes rx, rz)."""
    def make(bm):
        rnd = random.Random(seed)
        jag = [rnd.uniform(0.86, 1.12) for _ in range(segs)]
        rows = []
        for k in range(rings + 1):
            t = k / rings
            shrink = (1.0 - t) ** 1.25
            y = y0 - depth * t - (0.06 * depth if k == 0 else 0.0)
            row = []
            for i in range(segs):
                a = 2 * math.pi * i / segs
                wob = jag[i] * (1.0 + 0.08 * math.sin(a * 3 + k * 1.7 + seed))
                r = shrink * wob
                dy = rnd.uniform(-0.04, 0.04) * depth if 0 < k < rings else 0.0
                row.append(bm.verts.new(U(cx + math.cos(a) * rx * r, y + dy, cz + math.sin(a) * rz * r)))
            rows.append(row)
        tip = bm.verts.new(U(cx + rnd.uniform(-0.1, 0.1) * rx, y0 - depth * 1.12, cz))
        faces = []
        for k in range(rings):
            for i in range(segs):
                j = (i + 1) % segs
                faces.append(bm.faces.new((rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i])))
        for i in range(segs):
            faces.append(bm.faces.new((rows[rings][i], rows[rings][(i + 1) % segs], tip)))
        top = bm.verts.new(U(cx, y0, cz))
        faces += [bm.faces.new((rows[0][(i + 1) % segs], rows[0][i], top)) for i in range(segs)]
        inside = U(cx, y0 - depth * 0.4, cz)
        for f in faces:
            f.normal_update()
            mid = sum((v.co for v in f.verts), Vector()) / len(f.verts)
            if f.normal.dot(mid - inside) < 0:
                f.normal_flip()
    return make


def isle_rock(y0, depth):
    """The island's rock by height: strata of slate and lilac, darker toward its point, moss at its lip."""
    def rule(p, n):
        q = UP(p)
        t = (y0 - q.y) / max(0.01, depth)
        band = 0.5 + 0.5 * math.sin(q.y * 4.3 + 1.7 * noise(q * 0.35))
        c = mix(ISLE_ROCK[2], ISLE_ROCK[1], band)
        c = mix(c, ISLE_ROCK[0], max(0.0, min(1.0, t * 1.1)))
        if t < 0.09:
            c = mix(c, "#5FA85A", (0.09 - t) / 0.09)
        return c
    return rule


def sky_isle(B, x, y, z, size, seed, trees=1, falls=True, crystals=2, ruin=False):
    """An island floating in the sky (Skyward Sword's): a grassy cap rounded at its lip, rock tapering below it in strata,
    a round tree or two, a waterfall pouring off its edge, crystals; maybe a broken column."""
    rnd = random.Random(seed)
    rx, rz, depth = size, size * rnd.uniform(0.7, 1.0), size * rnd.uniform(1.1, 1.6)
    B.add(isle_underside(rx, rz, depth, segs=14, rings=6, seed=seed, y0=y, cx=x, cz=z), isle_rock(y, depth))
    cap = U(x, y + size * 0.05, z)
    B.add(blob(cap, (rx * 1.02, rz * 1.02, size * 0.2), seed + 3, 0.05, 2, flat_bottom=y - 0.02),
          by_y([(0.0, "#3E7E46"), (0.6, "#6CBA58"), (1.0, "#A8D870")], y - 0.1, y + size * 0.25), sphere=(U(x, y - size, z), 0.5))
    for t in range(trees):
        a = rnd.uniform(0, 2 * math.pi)
        tx, tz = x + math.cos(a) * rx * 0.45, z + math.sin(a) * rz * 0.45
        round_tree(B, tx, tz, size * rnd.uniform(0.9, 1.3), y0=y + size * 0.12, colour=rnd.choice(("#5DB04E", "#6CC060", "#4FA05A")),
                   seed=seed * 7 + t)
    if falls:
        # the waterfall: a bright ribbon from the lip down into the haze, foam at its top
        a = rnd.uniform(-0.9, 0.9) + (math.pi if x > 0 else 0.0)
        fx, fz = x + math.cos(a) * rx * 0.96, z + math.sin(a) * rz * 0.96
        length = depth * rnd.uniform(1.8, 2.6)
        out = Vector((math.cos(a), 0, math.sin(a)))
        waterfall(B, (fx, y + 0.02, fz), out, size * 0.55, length, seed=seed)
        B.add(blob(U(fx + out.x * 0.1, y + 0.05, fz + out.z * 0.1), (size * 0.34, size * 0.34, size * 0.12), seed + 11, 0.12, 1), "#F4FCFF",
              glow=0.4)
    for c in range(crystals):
        a = rnd.uniform(0, 2 * math.pi)
        cxp, czp = x + math.cos(a) * rx * 0.3, z + math.sin(a) * rz * 0.3
        tilt = U(math.cos(a) * 0.25, -1.0, math.sin(a) * 0.25) - U(0, 0, 0)
        B.add(crystal(U(cxp, y - depth * 0.6, czp), tilt, size * rnd.uniform(0.35, 0.6), size * 0.08), "#9AF4FF", glow=0.7)
    if ruin:
        column(B, x + rx * 0.2, z - rz * 0.25, size * 0.9, y + size * 0.12, r=size * 0.1, broken=True, seed=seed)


def waterfall(B, top, out, width, length, seed=0):
    """A waterfall from `top` (Unity) pouring out along `out` and down: a sheet bowing out as it falls, in columns of
    lighter and darker water (streaks) and rows fading into the haze below, bright where it leaves the lip."""
    rnd = random.Random(seed)
    o = Vector(top)
    d = Vector(out).normalized()
    side = Vector((-d.z, 0.0, d.x))
    cols, rows = 6, 7
    shade = [rnd.uniform(0.0, 1.0) for _ in range(cols + 1)]

    def make(bm):
        # two sheets a hair apart, each its own vertices (bmesh keeps one face per set of vertices): the front faces out
        for sheet, toward in ((0, 1.0), (1, -1.0)):
            grid_v = []
            for j in range(rows + 1):
                t = j / rows
                drop = length * t
                bow = 0.35 * width * math.sin(t * math.pi * 0.5)
                w = width * (1.0 - 0.25 * t)
                row = []
                for i in range(cols + 1):
                    u = i / cols - 0.5
                    q = o + side * (u * w) + d * (0.05 + bow - 0.012 * sheet) - Vector((0, drop, 0))
                    row.append(bm.verts.new(U(*q)))
                grid_v.append(row)
            want = (U(*d) - U(0, 0, 0)) * toward
            for j in range(rows):
                for i in range(cols):
                    f = bm.faces.new((grid_v[j][i], grid_v[j][i + 1], grid_v[j + 1][i + 1], grid_v[j + 1][i]))
                    f.normal_update()
                    if f.normal.dot(want) < 0:
                        f.normal_flip()

    def colour(p, n):
        q = UP(p)
        t = max(0.0, min(1.0, (o.y - q.y) / max(0.01, length)))
        u = (q - o).dot(side) / max(0.01, width) + 0.5
        k = shade[max(0, min(cols, int(round(u * cols))))]
        c = mix("#F2FCFF", "#A8E4FA", k * 0.8)
        return mix(c, "#E6DEFF", t ** 1.5 * 0.8)
    B.add(make, colour, glow=lambda p: 0.75 - 0.35 * max(0.0, min(1.0, (o.y - UP(p).y) / max(0.01, length))))


def column(B, x, z, h, y0, r=0.2, broken=False, seed=0, stone=None, rune=None):
    """A temple column: a square plinth and a ring, a twelve-sided shaft, its capital; broken = its top snapped off
    (a jagged end, a drum fallen at its foot)."""
    rnd = random.Random(seed)
    stone = stone or noisy("#CEC2DC", "#A698C0", 1.6, seed=seed)
    B.add(box((x, y0 + r * 0.35, z), (r * 3.0, r * 0.7, r * 3.0), bevel=r * 0.15), stone)
    B.add(cyl((x, y0 + r * 0.7, z), r * 1.22, r * 0.32, 14), stone)
    shaft = h - r * 1.6 if not broken else h * rnd.uniform(0.45, 0.75)
    B.add(cyl((x, y0 + r * 1.0, z), r, shaft, 12, r_top=r * 0.92), stone)
    top = y0 + r * 1.0 + shaft
    if not broken:
        B.add(cyl((x, top, z), r * 0.95, r * 0.25, 14, r_top=r * 1.3), stone)
        B.add(box((x, top + r * 0.4, z), (r * 3.0, r * 0.32, r * 3.0), bevel=r * 0.12), stone)
    else:
        B.add(rock_shape(U(x, top, z), (r * 1.0, r * 1.0, r * 0.55), seed=seed + 5, jag=0.35, subdiv=1), stone)
        a = rnd.uniform(0, 2 * math.pi)
        B.add(cyl((x + math.cos(a) * r * 3.0, y0 + r * 0.05, z + math.sin(a) * r * 3.0), r * 0.95, r * 1.7, 12,
                  axis=(math.cos(a + 1.2), 0.0, math.sin(a + 1.2))), stone)
    if rune:
        B.add(cyl((x, y0 + r * 1.0 + shaft * 0.45, z), r * 1.03, r * 0.16, 12), rune, glow=0.95)


# the walkway's columns: (along, height, broken on the left)
CLOUD_COLUMNS = ((-HALF + 0.2, 2.4, False), (-0.95, 1.4, True), (0.95, 1.1, True), (HALF - 0.2, 2.6, False))


def clouds_place(coll):
    """A floating walkway of old stones with glowing runes, high above a sea of clouds at dusk (the console polish of
    2026-11-25 rebuilt it: the first had faceted lilac lumps for clouds and rocks): the walkway on its own island (rock in
    strata, mossy lips, crystals and vines hanging under it), temple columns along it (some broken, a rune band on each), a
    ruined arch on an island beyond its far end framing the Dragon's peak, sky islands with trees and waterfalls, cumulus
    round it all and the cloud sea below, sky lanterns drifting."""
    rnd = random.Random(37)
    objs = [platform(coll, "clouds", CLOUD_STONE, stone=True, runes="#7DF2FF")]
    B = FastBuild("Clouds_Set")
    B.ao = 1.2
    stone = noisy("#CEC2DC", "#A698C0", 1.6, seed=3)
    # the walkway's island: its rock under the stones (the walkway's top at PLAT_Y), moss along its lips
    B.add(isle_underside(PLAT_W + 0.75, HALF + 0.55, 4.2, segs=20, rings=8, seed=4, y0=PLAT_Y - 0.22), isle_rock(PLAT_Y - 0.22, 4.2))
    for k in range(12):
        z = rnd.uniform(-HALF, HALF)
        s = rnd.choice((-1, 1))
        B.add(blob(U(s * (PLAT_W + rnd.uniform(0.15, 0.55)), PLAT_Y - 0.2, z), (0.36, 0.28, 0.14), 70 + k, 0.2, 1), "#6CB456",
              sphere=(U(s * PLAT_W, PLAT_Y - 0.6, z), 0.6))
    for k in range(11):
        B.add(crystal(U(rnd.uniform(-0.9, 0.9), PLAT_Y - 2.6, rnd.uniform(-HALF + 0.6, HALF - 0.6)),
                      U(rnd.uniform(-0.2, 0.2), -1, rnd.uniform(-0.2, 0.2)) - U(0, 0, 0), rnd.uniform(0.7, 1.5), rnd.uniform(0.1, 0.2)),
              "#9AF4FF", glow=0.6)
    # vines hanging from the walkway's lips
    for k in range(8):
        s = rnd.choice((-1, 1))
        z = rnd.uniform(-HALF + 0.3, HALF - 0.3)
        top = Vector((s * (PLAT_W + 0.4), PLAT_Y - 0.3, z))
        pts = [top + Vector((s * 0.05 * t, -0.55 * t, 0.06 * math.sin(t * 2.0 + k))) for t in range(5)]
        B.add(rope(pts, 0.025, 4), "#4E9A4A")
    # columns along the walkway: whole ones at its ends, broken ones between, a rune band glowing on each
    for z, h, broken in CLOUD_COLUMNS:
        for s in (-1, 1):
            br = broken if s < 0 else (not broken and z < 0)
            column(B, s * (PLAT_W + 0.38), z, h * (0.92 if s > 0 else 1.0), PLAT_Y - 0.05, r=0.17, broken=br,
                   seed=int(z * 10) + s * 3 + 50, stone=stone, rune="#FF7AE0")
    # the ruined arch beyond the far end, on its own island: two columns, an arc of wedge stones, a glowing keystone
    az = HALF + 3.6
    sky_isle(B, 0.0, -0.2, az, 2.7, 21, trees=0, falls=True, crystals=2)
    R, spring = 1.75, 2.5
    for s in (-1, 1):
        column(B, s * R, az, spring, -0.12, r=0.26, stone=stone, seed=60 + s)
    n = 11
    for k in range(n):
        a0, a1 = math.pi * k / n, math.pi * (k + 1) / n
        if k == 8:
            continue        # a stone fallen out of it
        inner, outer = R - 0.22, R + 0.32
        pts = [(math.cos(a0) * inner, math.sin(a0) * inner), (math.cos(a0) * outer, math.sin(a0) * outer),
               (math.cos(a1) * outer, math.sin(a1) * outer), (math.cos(a1) * inner, math.sin(a1) * inner)]
        B.add(prism(pts, Vector((0, spring + 0.2, az + 0.3)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.6, facing=(0, 0, -1)), stone)
    mid = math.pi * 0.5
    kr = R + 0.05
    B.add(prism([(math.cos(mid) * kr - 0.13, math.sin(mid) * kr - 0.12), (math.cos(mid) * kr + 0.13, math.sin(mid) * kr - 0.12),
                 (math.cos(mid) * kr, math.sin(mid) * kr + 0.18)], Vector((0, spring + 0.2, az - 0.31)), Vector((1, 0, 0)), Vector((0, 1, 0)),
                0.02, facing=(0, 0, -1)), "#7DF2FF", glow=1.0)
    # sky islands round the walkway, near enough to see from the duel's camera
    isles = ((-9.5, 1.0, 6.0, 2.2, 2, False), (8.5, 2.6, 9.0, 1.8, 1, True), (-6.5, 4.8, 16.0, 1.6, 1, False),
             (13.0, -0.8, 3.5, 2.6, 2, False), (-15.0, -1.5, -2.0, 2.4, 1, True), (5.0, 6.2, 22.0, 1.4, 1, False))
    for i, (x, y, z, size, trees, ruin) in enumerate(isles):
        sky_isle(B, x, y, z, size, 30 + i, trees=trees, ruin=ruin)
    # cumulus near the walkway's level, either side
    for i, (x, y, z, size) in enumerate(((-7.0, -2.2, 1.5, 2.2), (7.5, -2.8, 5.0, 2.6), (-11.0, 0.5, 11.0, 2.8), (12.0, 1.5, 14.0, 3.0),
                                         (3.0, -3.0, -6.0, 2.0))):
        cumulus(B, (x, y, z), size, 100 + i, puffs=6, subdiv=3)
    # sky lanterns drifting in the air round the walkway
    for k in range(10):
        # beside and beyond the walkway: never between the duel's camera (behind the hero, above, to its right) and the
        # fighters
        side = -1 if k % 2 else 1
        x = side * rnd.uniform(3.6, 9.0)
        z = rnd.uniform(0.5, 14.0)
        y = PLAT_Y + rnd.uniform(0.9, 4.0)
        B.add(box((x, y, z), (0.24, 0.32, 0.24), bevel=0.05), "#FFC8A0" if k % 2 else "#FFB4E0", glow=1.0)
        B.add(box((x, y - 0.19, z), (0.16, 0.04, 0.16)), "#6A4A5A")
    objs.append(B.to_object(coll))
    objs.append(clouds_far(coll))
    objs.append(cloud_sea(coll))
    objs.append(sky(coll, "Clouds_Sky", clouds_sky_colour, discs=[(CLOUDS_SUN, 2.8, "#FFE8B0")]))
    G = FastBuild("Clouds_Glow")
    for z, h, broken in CLOUD_COLUMNS:
        for s in (-1, 1):
            br = broken if s < 0 else (not broken and z < 0)
            if br:
                continue
            hh = h * (0.92 if s > 0 else 1.0)
            shaft = hh - 0.17 * 1.6
            halo(G, s * (PLAT_W + 0.38), PLAT_Y - 0.05 + 0.17 + shaft * 0.45, z, 0.3, "#FF9AE8")
    halo(G, 0.0, spring + 0.2 + kr, az - 0.35, 0.5, "#9AF4FF")
    objs.append(G.to_object(coll))
    return objs


def cloud_sea(coll):
    """The sea of clouds below (where a fighter pushed off falls: a puff, not a splash): wide cumulus pressed flat, pink-
    gold on top, lavender underneath (Tundu/Place _LITE, a little glow), thinner toward the horizon."""
    rnd = random.Random(41)
    B = FastBuild("Clouds_Sea")
    B.ao = 0.0
    for i in range(30):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(6, 85)
        x, z = math.cos(a) * r, math.sin(a) * r + 8.0
        size = rnd.uniform(5.0, 9.0) * (1.0 + r / 120.0)
        cumulus(B, (x, -6.2 + rnd.uniform(-1.0, 0.6), z), size, 200 + i, puffs=6 if r < 40 else 4, flat=0.22, glow=0.14,
                subdiv=2 if r < 45 else 1, stretch=1.4)
    obj = B.to_object(coll)
    obj["clouds"] = 1
    return obj


def clouds_far(coll):
    """Far off: towering cumulus banks lit by the sunset, distant sky islands, and the Dragon's peak far behind the arch:
    a dark spire of stacked crags, its lair glowing at the top, a dragon coiled round it."""
    rnd = random.Random(43)
    B = FastBuild("Clouds_Far")
    B.ao = 4.0
    for k in range(9):
        a = math.radians(rnd.choice((-1, 1)) * rnd.uniform(18, 95))
        r = rnd.uniform(70, 140)
        cumulus(B, (math.sin(a) * r, rnd.uniform(-2, 14), math.cos(a) * r), rnd.uniform(9, 16), 300 + k, puffs=6, flat=0.3, glow=0.12,
                subdiv=1, stretch=1.2, warm=0.5)
    for k in range(5):
        a = math.radians(rnd.choice((-1, 1)) * rnd.uniform(25, 80))
        r = rnd.uniform(34, 60)
        sky_isle(B, math.sin(a) * r, rnd.uniform(2, 12), math.cos(a) * r, rnd.uniform(2.6, 4.5), 400 + k, trees=1, falls=k % 2 == 0, crystals=1)
    # the Dragon's peak: crags stacked into a spire, darker as they rise into the sunset, the lair's red glow at its top
    pz = 185.0
    spire = by_y([(0.0, "#5A4A80"), (0.55, "#5E3E6E"), (0.9, "#8A3A4E"), (1.0, "#FF7A44")], -12, 62)
    for k, (y, s) in enumerate(((-4, 16), (12, 11), (26, 8), (38, 6), (48, 4.2), (56, 2.6))):
        B.add(rock_shape(U(rnd.uniform(-1.5, 1.5), y, pz + rnd.uniform(-2, 2)), (s, s * 0.9, s * 1.5), seed=77 + k, jag=0.42, subdiv=2), spire)
    B.add(blob(U(0, 61, pz), (3.2, 3.2, 2.4), seed=78, amp=0.25, subdiv=2), "#FF8A3A", glow=0.95)
    pts = [Vector((math.cos(t) * (10 - t * 0.6), 6 + t * 5.0, pz + math.sin(t) * (10 - t * 0.6))) for t in [k * 0.5 for k in range(20)]]
    B.add(rope(pts, 1.1, 10), by_y([(0.0, "#4A1A28"), (1.0, "#8A2E3E")], 6, 56))
    for k in range(4):
        a = math.radians(rnd.choice((-1, 1)) * rnd.uniform(30, 90))
        r = rnd.uniform(95, 150)
        B.add(rock_shape(U(math.sin(a) * r, 2, math.cos(a) * r), (12, 16, 10), seed=80 + k, jag=0.25, subdiv=2),
              by_y([(0.0, "#6A5E8C"), (1.0, "#A89CC4")], -4, 18))
    return B.to_object(coll)


def clouds_sky_colour(d):
    up = max(0.0, d.y)
    c = ramp([(0.0, "#FFD4A0"), (0.06, "#FFAAB4"), (0.2, "#D490D8"), (0.45, "#7C5CC0"), (0.75, "#3E3488"), (1.0, "#22205A")], up ** 0.75)
    k = max(0.0, d.dot(Vector(CLOUDS_SUN).normalized()))
    c = mix(c, "#FFE8B0", k ** 60 * 0.9 + k ** 8 * 0.35 + k ** 2 * 0.08)
    s = noise(Vector((d.x * 80.0, d.y * 80.0, d.z * 80.0)))
    if s > 0.64 and d.y > 0.38:
        c = mix(c, "#FFFFFF", min(1.0, (s - 0.64) * 6) * min(1.0, (d.y - 0.38) * 4))
    if d.y < 0:
        c = mix(c, "#F6C2DA", min(1.0, -d.y * 3))
    return c


# ------------------------------------------------------------------------------------------------- all

def objects():
    coll = bpy.data.collections.get("Places")
    return [o for o in coll.objects if o.type == "MESH"] if coll else []


def build(stages=STAGES):
    ta.clear_scene()
    coll = ta.collection("Places")
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    SEATS.clear()
    made = {}
    for s in stages:
        objs = {"lake": lake, "ship": ship, "castle": castle_place, "clouds": clouds_place}[s](coll)
        for o in objs:
            made[o.name] = ta.tri_count(o)
    return made


def bake_ao():
    """Each piece's occlusion on its own: the sets and platforms on a floor at the water (their posts go down into it),
    the far ones and the floating ones in the air; the skies, the water, the glows and the cloud sea none."""
    objs = [o for o in objects() if not o.get("sky") and not o.get("water") and not o.get("clouds") and not o.name.endswith("_Glow")]
    floating = [o for o in objs if o.name.startswith(("Clouds_", "Platform_Clouds")) or o.name.endswith("_Far")]
    grounded = [o for o in objs if o not in floating]
    return kit.bake_ao(grounded, samples=20) + kit.bake_ao(floating, samples=20, ground=False)


def export():
    objs = objects()
    for o in objs:
        o.location = (0, 0, 0)
    path = kit.export_fbx(objs, os.path.join(UNITY_ART, "Places.fbx"))
    info = {o.name: {"tris": ta.tri_count(o), "verts": len(o.data.vertices)} for o in objs}
    with open(os.path.join(HERE, "places.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, indent=1)
    for stage, seats in SEATS.items():
        with open(os.path.join(UNITY_ART, f"place_seats_{stage}.txt"), "w", encoding="utf-8", newline="\n") as f:
            for x, y, z, yaw in seats:
                f.write(f"{x:.2f} {y:.2f} {z:.2f} {yaw:.0f}\n")
    return path


# ------------------------------------------------------------------------------------------------- previews

# the game's duel camera (SwordGame's, Unity): behind and above the hero (its feet at z -0.9), at the opponent's face
DUEL_CAM = ((1.3, PLAT_Y + 2.15, -3.35), (-0.1, PLAT_Y + 1.1, 1.6), 43.0)   # SwordGame.DuelCamera, the hero at z -0.9
SIDE_CAM = ((5.2, PLAT_Y + 1.8, -0.4), (0.0, PLAT_Y + 0.7, 0.4), 46.0)
WIDE_CAM = ((-7.5, PLAT_Y + 5.5, -9.0), (0.0, PLAT_Y + 0.5, 2.0), 50.0)
SKY_HEX = {"lake": "#8CCBFF", "ship": "#D86A9A", "castle": "#141A40", "clouds": "#B07ADC"}


def stand_ins(coll):
    """Two fighters to frame the shots: the hero (a pale see-through figure in the game) and the opponent."""
    out = []
    for name, z, colour in (("StandHero", -0.9, "#B8D8FF"), ("StandFoe", 0.9, "#E8403A")):
        B = Build(name)
        y0 = PLAT_Y
        B.add(ball((0, y0 + 0.25, z), (0.1, 0.25, 0.1)), "#2E2A40")
        B.add(ball((0, y0 + 0.62, z), (0.22, 0.24, 0.17)), colour)
        B.add(ball((0, y0 + 1.12, z), (0.3, 0.29, 0.28)), "#FFD9C2")
        out.append(B.to_object(coll))
    return out


def preview(stages=STAGES):
    out_dir = os.path.join(HERE, "previews")
    os.makedirs(out_dir, exist_ok=True)
    coll = ta.collection("PlacesPreview")
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    figures = stand_ins(coll)
    kit.sun(rotation_deg=(48, 0, 155))
    paths = []
    objs = objects()
    for s in stages:
        prefix = PREFIX[s]
        for o in objs:
            o.hide_render = not (o.name.startswith(prefix + "_") or o.name == f"Platform_{prefix}") or o.name.endswith("_Glow")
        for f in figures:
            f.hide_render = False
        kit.world_colour(SKY_HEX[s])
        for shot, (cam, look, fov) in (("duel", DUEL_CAM), ("side", SIDE_CAM), ("wide", WIDE_CAM)):
            kit.camera("PlaceCam", U(*cam), U(*look), fov_v_deg=fov, clip=900.0)
            paths.append(kit.render(os.path.join(out_dir, f"place_{s}_{shot}.png"), res=(1280, 720)))
    return paths
