"""Building blocks for Dueli!'s art (2026-12-22; inside Blender 5.1, headless): Boks!'s (art/ring/common.py: geometry in Unity
coordinates, colours at the corners, previews that draw as the game's shader does) plus painted daylight for the places: every
corner's light is worked out here, once: the sun (with what stands in its way), the sky's blue from above, the ground's warmth
from below, the corners that get little of either, and the haze of the distance. The game only shows the colours."""
import math
import os
import random
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ring"))  # (after this folder: both have an arena.py)
import common as k  # noqa: E402
from common import Piece, WHITE, mat, own, U, rgb  # noqa: E402,F401

k.ART = os.path.join(k.REPO, "unity", "MoveItGames", "Assets", "Games", "Blade", "Art")
k.PREVIEWS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews")
k.LIGHT = "blade_light.png"

SUN = Vector((-0.46, 0.74, -0.42)).normalized()  # toward it (Unity): high, behind the person's left shoulder
SUNLIGHT, SKYLIGHT, BOUNCE = (0.98, 0.93, 0.80), (0.40, 0.50, 0.66), (0.24, 0.22, 0.17)
HAZE = (0.66, 0.85, 0.96)


def mix(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(x + (y - x) * t for x, y in zip(rgb(a), rgb(b)))


def times(c, m):
    m = m if isinstance(m, tuple) else (m, m, m)
    return tuple(x * y for x, y in zip(rgb(c), m))


def step(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def back(v):
    """A Blender place or way in Unity's axes."""
    return Vector((-v.x, v.z, -v.y))


def lin(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def srgb(v):
    v = max(0.0, min(1.0, v))
    return v * 12.92 if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055


def hemisphere(n, seed=3):
    rnd = random.Random(seed)
    out = []
    for i in range(n):
        z = (i + 0.5) / n
        a = i * 2.399963 + rnd.random() * 0.2
        r = math.sqrt(1 - z * z)
        out.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    return out


RAYS = hemisphere(20)


def sunlit(objects, blockers=None, reach=9.0, haze=520.0, shadow=60.0, ao=0.75, sun=SUN, sunlight=SUNLIGHT, skylight=SKYLIGHT, haze_colour=HAZE, floor=None):
    """Paints the light into the objects' colours. blockers: what throws shadows (all of them if None)."""
    trees = []
    for ob in (blockers if blockers is not None else objects):
        me = ob.data
        me.calc_loop_triangles()
        trees.append(BVHTree.FromPolygons([v.co[:] for v in me.vertices], [t.vertices[:] for t in me.loop_triangles], epsilon=0.0))

    def hit(at, way, far):
        for t in trees:
            if t.ray_cast(at, way, far)[0] is not None:
                return True
        return False
    s = U(sun).normalized()
    count = 0
    for ob in objects:
        me = ob.data
        col = me.color_attributes["Col"]
        normals = [Vector(c.vector) for c in me.corner_normals]
        seen = {}
        for i, loop in enumerate(me.loops):
            c = col.data[i].color
            if c[3] > 1.5:      # painted already: left alone
                col.data[i].color = (c[0], c[1], c[2], 1.0)
                continue
            n = normals[i]
            key = (loop.vertex_index, round(n.x, 1), round(n.y, 1), round(n.z, 1))
            if key not in seen:
                at = me.vertices[loop.vertex_index].co + n * 0.02 * (1 + me.vertices[loop.vertex_index].co.length * 0.01)
                d = max(0.0, n.dot(s))
                lit = 0.0
                if d > 0.0:
                    lit = d ** 0.8 * (0.0 if hit(at, s, shadow) else 1.0)
                t1 = n.orthogonal().normalized()
                t2 = n.cross(t1)
                closed = sum(1 for r in RAYS if hit(at, t1 * r.x + t2 * r.y + n * r.z, reach)) / len(RAYS) if ao else 0.0
                open_ = 1 - ao * closed
                up = 0.5 + 0.5 * n.z
                seen[key] = tuple((sunlight[j] * lit + skylight[j] * (0.45 + 0.55 * up) * open_ + BOUNCE[j] * (1 - up) * open_) for j in range(3))
                count += 1
            light = seen[key]
            glow = 1.0 - c[3]   # alpha 1: lit; 0: its own light (a lamp, a screen)
            p = me.vertices[loop.vertex_index].co
            h = 1 - math.exp(-p.length / haze) if haze else 0.0
            out = []
            for j in range(3):
                a = lin(c[j])
                v = a * (light[j] * (1 - glow) + glow)
                v = v / (1 + max(0.0, v - 0.75) * 0.55)
                out.append(srgb(v * (1 - h) + lin(haze_colour[j]) * h))
            col.data[i].color = (*out, 1.0)
    print("lit", count, "corners of", len(objects), "pieces")


def paint(c):
    """A colour the daylight falls on."""
    return (rgb(c), 0.999)


def lamp(c):
    """A colour that is its own light."""
    return (rgb(c), 0.0)


def plain(name="plain"):
    """The previews' material for painted places: just the corners' colours."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    g = nt.nodes.new("ShaderNodeGamma")
    g.inputs[1].default_value = 2.2
    e = nt.nodes.new("ShaderNodeEmission")
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(vc.outputs[0], g.inputs[0])
    nt.links.new(g.outputs[0], e.inputs[0])
    nt.links.new(e.outputs[0], o.inputs[0])
    m.use_backface_culling = True
    return m


def curve(pts, n):
    P = [Vector(q) for q in pts]
    out = []
    m = len(P) - 1
    for i in range(n + 1):
        u = i / n * m
        a = min(int(u), m - 1)
        t = u - a
        p0, p1, p2, p3 = P[max(a - 1, 0)], P[a], P[a + 1], P[min(a + 2, m)]
        out.append(tuple(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)))
    return out


def box(p, at, size, colour, turn=0.0, bevel=0.0, top=None, bottom=True):
    """A box from its middle; turned about y (degrees); top: another colour for its upper side."""
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2

    def w(x, y, z):
        return (at[0] + x * c + z * s, at[1] + y, at[2] - x * s + z * c)
    b = bevel
    if b <= 0:
        ring_ = [(-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz)]
        for i in range(4):
            a, d = ring_[i], ring_[(i + 1) % 4]
            p.grid([[w(a[0], -hy, a[1]), w(d[0], -hy, d[1])], [w(a[0], hy, a[1]), w(d[0], hy, d[1])]], colour, out=at)
        p.grid([[w(-hx, hy, -hz), w(hx, hy, -hz)], [w(-hx, hy, hz), w(hx, hy, hz)]], top or colour, out=at)
        if bottom:
            p.grid([[w(-hx, -hy, -hz), w(hx, -hy, -hz)], [w(-hx, -hy, hz), w(hx, -hy, hz)]], colour, out=at)
        return
    ring_ = lambda e: [(-hx + e, -hz), (hx - e, -hz), (hx, -hz + e), (hx, hz - e), (hx - e, hz), (-hx + e, hz), (-hx, hz - e), (-hx, -hz + e)]
    full, tight = ring_(b), [(x * (1 - b / hx), z * (1 - b / hz)) for x, z in ring_(b)]
    rows = [[w(x, -hy, z) for x, z in full], [w(x, hy - b, z) for x, z in full], [w(x, hy, z) for x, z in tight]]
    p.grid(rows, lambda i, j: colour if i < 2 else (top or colour), around=True, out=at)
    p.grid([[w(x, hy, z) for x, z in tight][:4], [w(x, hy, z) for x, z in tight][:3:-1]], top or colour, out=at)


def beam(p, a, b, r, colour, sides=4):
    p.tube([a, b], r, colour, around=sides, caps=False)


def sheet(p, rows, colour, under=None, uv2=None, gap=0.006):
    """Cloth, a leaf: seen from both sides. under: the other side's colour (a function or one), else the same."""
    n, m = len(rows), len(rows[0])
    a, b_, c = Vector(rows[0][0]), Vector(rows[0][-1]), Vector(rows[-1][m // 2])
    if (b_ - a).cross(c - a).length < 1e-6:
        c = Vector(rows[-1][0])
    nor = (b_ - a).cross(c - a).normalized()
    mid = (a + b_ + c) / 3
    p.grid(rows, colour, out=tuple(mid - nor * 50), uv2=uv2)
    p.grid([[tuple(Vector(q) - nor * gap) for q in r] for r in rows], colour if under is None else under, out=tuple(mid + nor * 50), uv2=uv2)
