"""Shared pieces for Lunapark!'s art (art/arcade, Blender 5.1 headless): the palette, the shapes in Unity coordinates,
bulbs that chase, and the build/export plumbing. Like Superboks!'s arenas and Vrapo!'s valley there are no textures:
every vertex carries what the game's Tundu/Fair shader needs (kit.py's convention):

    colour  rgb = its own colour (linear), a = baked ambient occlusion
    uv0     u = a bulb's chase group (0 = steady, 0.25 / 0.5 / 0.75 = groups 1, 2, 3: the shader lights them in turn),
            v = how much it glows (bulbs, neon, windows: their own colour whatever the light)

Everything is built where it stands in Unity coordinates (x right, y up, z away from the midway's camera); the shapes
here take Unity points and turn them into Blender's (kit.U) themselves.
"""

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
for sub in ("..", os.path.join("..", "tools"), os.path.join("..", "runner"), os.path.join("..", "boxing")):
    p = os.path.normpath(os.path.join(HERE, sub))
    if p not in sys.path:
        sys.path.insert(0, p)
import tundu_art as ta  # noqa: E402
import kit  # noqa: E402
from kit import U, mix, rgb  # noqa: E402
import arena  # noqa: E402
from arena import FastBuild, UP, ball, box, circle, cyl, grid, prism, rect, sag, star, wall  # noqa: E402,F401

UNITY_ART = os.path.join(ta.REPO, "unity", "MoveItGames", "Assets", "Games", "Arcade", "Art")

# The palette (sRGB). Brand colours first (brand.json), then the fair's own.
C = dict(
    night="#141938", navy="#1E2A5C", ink="#2A2346", plum="#3A2A58",
    cream="#FFF3DC", cream_dark="#EAD9BA", white="#FFFFFF",
    coral="#FF5A4E", red="#E8403A", leaf="#70D66B", leaf_dark="#3FA650", grape="#7A61FF", grape_dark="#5A44D6",
    sky="#30C6F5", sky_dark="#1E96D6", sun="#FFC93C", sun_dark="#E8A21E", orange="#FF8A3D", orange_dark="#E0662A",
    pink="#FF7AB8", pink_light="#FFC2DE", teal="#2EC4B6", mint="#9EF0D6",
    gold="#FFD45A", gold_dark="#C99A2E",
    wood="#B97A4A", wood_dark="#7E4F30", wood_light="#D9A270", wood_deep="#5E3A24",
    metal="#C9CED9", metal_dark="#5A6178", iron="#3A3E58",
    pave="#6E6584", pave_light="#82799A", pave_dark="#5A526E", grout="#3E3854",
    grass="#2E6A55", grass_dark="#22503F", grass_light="#3A7E62", dirt="#6A5A6E",
    hill="#262A5A", hill_far="#34336A", hill_near="#1F2A4E",
    bulb="#FFE6A8", bulb_warm="#FFCF7A", bulb_pink="#FF9AD0", bulb_blue="#9AE6FF", bulb_green="#C4FF9E",
    water="#3CC4EE", water_deep="#1F86C8", tile="#E6F0FA", tile_dark="#B8CCE0",
    skin_mole="#9A6A4A", mole_belly="#F2D2B0", nose="#FF8FA8",
    black="#1E1A2A", shine="#FFFFFF",
)

BOOTH_COLOURS = dict(Godit="coral", Fruta="leaf", Muri="grape", Kap="sky", Zogu="sun", Koshi="orange", Prizes="pink")


def col(name):
    """A palette name, a hex or an rgb triple -> rgb."""
    if isinstance(name, str) and name in C:
        return rgb(C[name])
    return rgb(name)


def shade(c, k):
    return kit.shade(col(c), k)


def tint(c, toward, t):
    return mix(col(c), col(toward), t)


# ------------------------------------------------------------------------------------------------- shapes (Unity)

def rbox(c, size, yaw=0.0, segs=10, rings=8, power=5.0):
    """A soft box (a superellipsoid: power 2 = an ellipsoid, higher = squarer), centre c, size (sx, sy, sz)."""
    return kit.rounded_box(U(*c), (size[0] / 2, size[2] / 2, size[1] / 2), rot_z=math.radians(-yaw), segs=segs, rings=rings,
                           power=power)


def egg(c, radii, segs=14, rings=10, rot=(0.0, 0.0, 0.0)):
    """An ellipsoid: centre c, radii (rx, ry, rz) along Unity x, y, z (rot: degrees about Blender's axes)."""
    return kit.ellipsoid(U(*c), (radii[0], radii[2], radii[1]), rot=rot, segs=segs, rings=rings)


def tube(pts, radii, segs=10, sub=3, cap=True, start_cap=False):
    """A smooth tube through Unity points."""
    return kit.tube([U(*p) for p in pts], radii, segs=segs, sub=sub, cap=cap, start_cap=start_cap)


def lump(c, radii, seed=0, amp=0.07, subdiv=3, flat_bottom=None):
    """A soft lumpy ball (clouds, crowns, candy floss): kit.blob in Unity coordinates (flat_bottom = a Unity height)."""
    return kit.blob(U(*c), (radii[0], radii[2], radii[1]), seed=seed, amp=amp, subdiv=subdiv,
                    flat_bottom=None if flat_bottom is None else flat_bottom)


def ring_pts(c, r, n=24, axis="z", start=0.0, end=360.0):
    """Points round a circle in the plane facing `axis` (a Unity axis name)."""
    out = []
    closed = abs(end - start) >= 359.9
    count = n if closed else n + 1
    for k in range(count):
        a = math.radians(start + (end - start) * k / n)
        ca, sa = math.cos(a) * r, math.sin(a) * r
        if axis == "z":
            out.append((c[0] + ca, c[1] + sa, c[2]))
        elif axis == "y":
            out.append((c[0] + ca, c[1], c[2] + sa))
        else:
            out.append((c[0], c[1] + sa, c[2] + ca))
    if closed:
        out.append(out[0])
    return out


def torus(c, r, thick, axis="z", segs=8, n=28):
    """A ring (a tube round a circle)."""
    pts = ring_pts(c, r, n, axis)
    return tube(pts, thick, segs=segs, sub=1, cap=False)


def slab(pts, thick):
    """A thin closed slab from 4 Unity corner points (in order round it), `thick` behind its front."""
    def make(bm):
        P = [Vector(p) for p in pts]
        n = (P[1] - P[0]).cross(P[3] - P[0]).normalized()
        top = [bm.verts.new(U(*p)) for p in P]
        bot = [bm.verts.new(U(*(p - n * thick))) for p in P]
        faces = [bm.faces.new(top), bm.faces.new(list(reversed(bot)))]
        for k in range(4):
            faces.append(bm.faces.new((top[k], bot[k], bot[(k + 1) % 4], top[(k + 1) % 4])))
        bmesh.ops.recalc_face_normals(bm, faces=faces)
    return make


def disc(c, r, facing, n=20, thick=0.02):
    """A thin round plate facing a Unity direction."""
    f = Vector(facing).normalized()
    ref = Vector((0, 1, 0)) if abs(f.y) < 0.9 else Vector((1, 0, 0))
    u = f.cross(ref).normalized()
    v = f.cross(u).normalized()
    return prism(circle(r, n), Vector(c) - f * thick * 0.5, u, v, thick, f)


def cone_y(base, r, h, segs=12, r_top=0.0):
    """A cone (or frustum) standing up from `base`."""
    return cyl(base, r, h, segs=segs, r_top=r_top)


def clip_x(make, keep_positive=True, x0=0.0):
    """A shape cut in half by the Unity plane x = x0, keeping one side (fruit halves)."""
    def made(bm):
        make(bm)
        geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
        # Unity x = -Blender x
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(-x0, 0, 0), plane_no=(1, 0, 0),
                               clear_inner=not keep_positive, clear_outer=keep_positive)
    return made


# ------------------------------------------------------------------------------------------------- bulbs

def bulb(B, c, r=0.045, group=0, colour="bulb", segs=6, rings=4):
    """A light bulb: glows; `group` 1..3 chases (the shader lights the groups in turn), 0 = steady."""
    B.add(ball(c, r, segs=segs, rings=rings), col(colour), sway=group * 0.25, glow=1.0)


def bulbs_along(B, pts, spacing, r=0.045, chase=True, colours=("bulb",), start=0, sag_drop=0.0, segs=6, rings=4):
    """Bulbs every `spacing` metres along a polyline of Unity points; their chase groups go round 1, 2, 3."""
    P = [Vector(p) for p in pts]
    total = sum((P[i + 1] - P[i]).length for i in range(len(P) - 1))
    n = max(1, int(total / spacing))
    k = start
    for i in range(n + 1):
        d = total * i / n
        for j in range(len(P) - 1):
            seg = (P[j + 1] - P[j]).length
            if d <= seg or j == len(P) - 2:
                p = P[j].lerp(P[j + 1], min(1.0, d / max(1e-6, seg)))
                break
            d -= seg
        bulb(B, tuple(p), r, group=(k % 3) + 1 if chase else 0, colour=colours[k % len(colours)], segs=segs, rings=rings)
        k += 1
    return k


def string_lights(B, a, b, drop, spacing=0.45, r=0.05, colours=("bulb", "bulb_pink", "bulb", "bulb_blue"), wire="iron"):
    """A wire hanging between a and b with bulbs on little stems all along it."""
    pts = sag(a, b, drop, n=10)
    B.add(tube([tuple(p) for p in pts], 0.012, segs=4, sub=2, cap=False), col(wire))
    bulbs_along(B, [tuple(p - Vector((0, 0.05, 0))) for p in pts], spacing, r=r, colours=colours, chase=True, segs=5, rings=3)


# ------------------------------------------------------------------------------------------------- objects

def collection(name="Arcade"):
    return ta.collection(name)


def objects(coll_name="Arcade"):
    coll = bpy.data.collections.get(coll_name)
    return [o for o in coll.objects if o.type == "MESH"] if coll else []


def clear(coll_name):
    for name in ("Cube", "Light", "Camera"):
        o = bpy.data.objects.get(name)
        if o is not None:
            bpy.data.objects.remove(o, do_unlink=True)
    coll = ta.collection(coll_name)
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    return coll


def finish(B, coll, ao=1.0, ground=True, sky=False):
    B.ao = ao
    obj = B.to_object(coll)
    if not ground:
        obj["floating"] = 1
    if sky:
        obj["sky"] = 1
    return obj


def rng(seed):
    return random.Random(seed)


def M(c):
    return Matrix.Translation(U(*c))
