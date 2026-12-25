"""Where they box (2026-12-25): a ring, and three places it can stand in. Unity's axes, metres; the canvas is y 0, the ring's middle the origin, the ground
round it at GROUND. One stands at -z and looks along +z; in a match for two the other one looks back."""
import math
import os
import random

import bpy
from mathutils import Matrix, Vector

import kit
import boxers as bx
from kit import Piece, TAU, U, WHITE, give, lamp, rb, smooth as S, sky, stuff

HALF, POST, GROUND = 3.6, 3.2, -0.95
ROPES = [1.30, 0.92, 0.54]
FINE = True     # False: as the game draws it (bake.py): everything as round as its size in the picture asks for


def round_(at, r, around, along=None):
    """How many corners round (and along) something of radius r gets there."""
    if FINE:
        return around, along
    px = 1100 * r / max(3.0, math.hypot(at[0], at[2]) + 1.0)
    n = max(5, min(around, int(5 + 0.62 * px ** 0.75)))
    return n, max(4, min(along, int(n * 0.62))) if along else None


def fewer(ob, triangles):
    """Not more triangles than this, in the game."""
    if not FINE:
        d = ob.modifiers.new("d", "DECIMATE")
        dg = bpy.context.evaluated_depsgraph_get()
        me = ob.evaluated_get(dg).to_mesh()
        d.ratio = min(1.0, triangles / max(1, sum(len(f.vertices) - 2 for f in me.polygons)))
    return ob


def thick(ob, t):
    """A thin sheet's thickness (the game draws both its sides)."""
    if FINE:
        ob.modifiers.new("t", "SOLIDIFY").thickness = t


# ---- shapes

def box(name, at, size, mat, turn=0.0, bevel=0.03, tilt=0.0):
    me = bpy.data.meshes.new(name)
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[2], v.co.z * size[1]))
    b = min(bevel, min(size) * 0.45)
    far = not FINE and math.hypot(at[0], at[2]) > 7.5
    if b > 0.001 and not far:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, segments=3 if FINE else 1, affect="EDGES", profile=0.6)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location, ob.rotation_euler = U(at), (math.radians(tilt), 0, -math.radians(turn))
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(40))
    me.materials.append(mat)
    return ob


def lathe(name, prof, mat, at=(0, 0, 0), around=28, sharp=50, squash=1.0):
    p = Piece(name)
    if around > 6:
        around = round_(at, max(q[1] for q in prof), around)[0]
    p.lathe(prof, WHITE, around=around, at=at, squash=squash)
    return give(p.finish(sharp=sharp), mat)


def tube(name, pts, r, mat, around=10):
    p = Piece(name)
    if not FINE:
        R = max(r) if isinstance(r, (list, tuple)) else r
        around = max(3 if R < 0.02 else 4, round_(pts[0], R, around)[0] - 1)
        if R < 0.02 and len(pts) > 12:
            pts = pts[::2] if len(pts) % 2 else pts
    p.tube(pts, r, WHITE, around=around)
    return give(p.finish(), mat)


def egg(name, at, r, mat, around=24, along=16, turn=None):
    p = Piece(name)
    around, along = round_(at, max(r), around, along)
    p.egg(at, r, WHITE, turn, around=around, along=along)
    return give(p.finish(), mat)


def sheet(name, a, b, c, d, mat, nu=1, nv=1):
    """A flat piece, a b along its lower edge, d c along its upper."""
    p = Piece(name)
    A, B, C, D = (Vector(q) for q in (a, b, c, d))
    rows = [[tuple((A * (1 - i / nu) + B * (i / nu)) * (1 - j / nv) + (D * (1 - i / nu) + C * (i / nu)) * (j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]
    p.grid(rows, WHITE, uv=lambda j, i: (i / nu, j / nv))
    return give(p.finish(), mat)


def disc(name, at, r0, r1, mat, n=96, y=0.004):
    p = Piece(name)
    p.grid([[(at[0] + r * math.cos(TAU * j / n), at[1] + y, at[2] + r * math.sin(TAU * j / n)) for j in range(n)] for r in (r0, r1)], WHITE, around=True, out=lambda m: Vector((0, 0, 1)))
    return give(p.finish(), mat)


# ---- the ring, in a place's colours

def ring(canvas, circle, border, skirt, ropes, corners, pad="#FFF6E6", trim="#FFFFFF"):
    """corners: colours at (-x, -z), (+x, -z), (+x, +z), (-x, +z)."""
    cv = stuff("Canvas", canvas, rough=0.92, spec=0.12)
    p = Piece("canvas")
    n = 24
    at = [-HALF + 2 * HALF * i / n for i in range(n + 1)]
    p.grid([[(x, 0, z) for x in at] for z in at], WHITE, out=(0, -1, 0))
    give(p.finish(), cv)
    b = stuff("Border", border, rough=0.9, spec=0.12)
    w = 0.62
    for s in range(4):
        c, d = round(math.cos(TAU * s / 4)), round(math.sin(TAU * s / 4))
        q = lambda u, v: (u * c + v * d, 0.003, -u * d + v * c)
        e = HALF
        sheet("border", q(-e, e - w), q(e - w, e - w), q(e - w, e), q(-e, e), b, 6, 1)
    disc("circle", (0, 0, 0), 1.86, 2.06, stuff("Circle", circle, rough=0.9, spec=0.12))
    # the apron
    sk = stuff("Skirt", skirt, rough=0.8, spec=0.2)
    p = Piece("skirt")
    for s in range(4):
        c, d = math.cos(TAU * s / 4), math.sin(TAU * s / 4)
        w_ = lambda u, y, r: (u * c + r * d, y, -u * d + r * c)
        p.grid([[w_(u * r, y, r) for u in (-1, -0.5, 0, 0.5, 1)] for y, r in ((0.0, HALF), (-0.018, HALF + 0.035), (-0.06, HALF + 0.05), (-0.10, HALF + 0.05))], WHITE, out=(0, -0.4, 0))
    give(p.finish(sharp=40), stuff("Rim", trim, rough=0.7))
    p = Piece("skirt")
    for s in range(4):
        c, d = math.cos(TAU * s / 4), math.sin(TAU * s / 4)
        w_ = lambda u, y, r: (u * c + r * d, y, -u * d + r * c)
        m = 72
        p.grid([[w_(-HALF - 0.03 + 2 * (HALF + 0.03) * i / m, y, HALF + 0.030 + 0.022 * f * math.cos(TAU * i / 6)) for i in range(m + 1)] for y, f in ((-0.09, 0.1), (-0.3, 0.7), (GROUND, 1.0))], WHITE, out=(0, -0.5, 0))
    give(p.finish(), sk)
    # corners: a round padded post with a ball on it
    for (sx, sz), col in zip(((-1, -1), (1, -1), (1, 1), (-1, 1)), corners):
        x, z = sx * POST, sz * POST
        m = stuff("Post " + col, col, rough=0.45, spec=0.35, coat=0.15)
        near = "near" if sz < 0 else "far"
        lathe(f"post {near}", [(0.0, 0.10), (0.02, 0.185), (0.06, 0.205), (1.40, 0.205), (1.46, 0.185), (1.48, 0.10), (1.49, 0.0005)], m, (x, 0, z), 32)
        lathe(f"post {near}", [(1.47, 0.0005), (1.475, 0.085), (1.49, 0.115), (1.53, 0.128), (1.58, 0.118), (1.615, 0.08), (1.63, 0.0005)], stuff("Ball", "#FFC93C", rough=0.35, coat=0.3), (x, 0, z), 28)
        for y0, y1 in ((0.20, 0.30), (1.10, 1.20)):
            lathe(f"post {near}", [(y0, 0.203), (y0 + 0.01, 0.213), (y1 - 0.01, 0.213), (y1, 0.203)], stuff("Post band", pad, rough=0.6), (x, 0, z), 32)
    a = POST - 0.10
    for side, (x0, z0), (x1, z1) in (("near", (-a, -POST), (a, -POST)), ("left", (-POST, -a), (-POST, a)), ("far", (-a, POST), (a, POST)), ("right", (POST, a), (POST, -a))):
        for y, c in zip(ROPES, ropes):
            pts = [(x0 + (x1 - x0) * i / 18, y - 0.035 * math.sin(math.pi * i / 18), z0 + (z1 - z0) * i / 18) for i in range(19)]
            tube(f"rope {side}", pts, 0.030, stuff("Rope " + c, c, rough=0.5, spec=0.3, coat=0.1), 12)
        for f in (0.33, 0.67):
            x, z = x0 + (x1 - x0) * f, z0 + (z1 - z0) * f
            tube(f"rope {side}", [(x, ROPES[-1] - 0.03, z), (x, ROPES[0] - 0.02, z)], 0.014, stuff("Tie", pad, rough=0.7), 8)


# ---- the people who watch: heads, shirts, two mitts that clap

FAN_SHIRTS = ["#F2564A", "#2F7FE8", "#FFC93C", "#35BDB2", "#9B6FD6", "#8CC152", "#F79AB8", "#F4F6FA", "#F6A83A", "#5B8DEF"]


def fan(at, turn, seed, cheer=0.0, size=1.0):
    r = random.Random(seed)
    girl = r.random() < 0.5
    skin = r.choice(list(bx.SKIN.values()))
    hair_c = r.choice(list(bx.HAIR.values())[:5])
    hair = r.choice(["long", "bob", "buns", "tail", "puff"] if girl else ["short", "side", "bowl", "puff", "spikes"])
    shirt = r.choice(FAN_SHIRTS)
    cache = fan.cache
    sk = bx.face_stuff("Fan " + skin, skin)
    parts = []
    row = r.choice([1, 2, 6, 4, 10] if girl else [0, 3, 7, 8, 11])
    look = 3 if cheer > 0.3 else 0

    def part(key, make, mat):
        if key not in cache:
            ob = make()
            cache[key] = ob.data
            bpy.data.objects.remove(ob)
        ob = bpy.data.objects.new("fan", cache[key])
        bpy.context.scene.collection.objects.link(ob)
        if ob.data.materials:
            ob.material_slots[0].link = "OBJECT"
            ob.material_slots[0].material = mat
        else:
            ob.data.materials.append(mat)
            ob.material_slots[0].link = "OBJECT"
            ob.material_slots[0].material = mat
        parts.append(ob)
        return ob

    def head():
        h = rb.head()
        for q in h.data.uv_layers["UVMap"].data:
            u, v = q.uv
            q.uv = ((look + 0.004 + u * 0.992) / 8, 1 - (row + 1 - (0.004 + v * 0.992)) / 16) if (u, v) != (0.0, 0.0) else (0.0005, 1 - (row + 0.999) / 16)
        return h
    lift = 0.10 * cheer * r.random()
    place = []
    place.append((part(("head", row, look), head, sk), (0, 1.12, 0)))
    place.append((part(("hair", hair), bx.HAIRS[hair], stuff("Fan hair " + hair_c, hair_c, rough=0.5)), (0, 1.12, 0)))

    def body():
        p = Piece("body")
        bx.loft(p, [(0.0, 0.150, 0.130), (0.25, 0.156, 0.130), (0.55, 0.156, 0.126), (0.72, 0.146, 0.116), (0.80, 0.122, 0.098), (0.86, 0.080, 0.070), (0.875, 0.05, 0.048), (0.95, 0.045, 0.045)], 20)
        return p.finish(sharp=60)
    place.append((part("body", body, stuff("Fan shirt " + shirt, shirt, rough=0.85, sheen=0.2)), (0, 0.0, 0)))

    def mitt():
        p = Piece("mitt")
        p.egg((0, 0, 0), (0.058, 0.064, 0.052), WHITE, around=14, along=10)
        return p.finish()
    for s in (-1, 1):
        up = cheer * (0.55 + 0.35 * r.random())
        place.append((part("mitt", mitt, sk if False else stuff("Fan hand " + skin, skin, rough=0.62)), (s * (0.21 + 0.10 * up), 0.62 + 0.62 * up, 0.17 - 0.08 * up)))
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    for ob, (x, y, z) in place:
        x, y, z = x * size, y * size + lift, z * size
        ob.location = U((at[0] + x * c + z * d, at[1] + y, at[2] - x * d + z * c))
        ob.rotation_euler = (0, 0, -math.radians(turn))
        ob.scale = (size,) * 3
    return parts


fan.cache = {}


def rough_fan(at, turn, seed, cheer=0.0, size=1.0):
    """The same person for the game: few corners; uv2 = (when they move, which part: 0.5 body, 1 head, 2 a hand). See fan."""
    r = random.Random(seed)
    girl = r.random() < 0.5
    skin = r.choice(list(bx.SKIN.values()))
    hair_c = r.choice(list(bx.HAIR.values())[:5])
    hair = r.choice(["long", "bob", "buns", "tail", "puff"] if girl else ["short", "side", "bowl", "puff", "spikes"])
    shirt = r.choice(FAN_SHIRTS)
    row = r.choice([1, 2, 6, 4, 10] if girl else [0, 3, 7, 8, 11])
    near = math.hypot(at[0], at[2]) < 7.0
    own = r.random()
    cache = rough_fan.cache
    if hair not in cache:
        ob = bx.HAIRS[hair]()
        out = {}
        for want in (70, 40):
            for q in list(ob.modifiers):
                ob.modifiers.remove(q)
            ob.modifiers.new("d", "DECIMATE").ratio = want / max(1, sum(len(f.vertices) - 2 for f in ob.data.polygons))
            me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
            out[want] = ([kit.back(v.co) for v in me.vertices], [tuple(f.vertices) for f in me.polygons])
        bpy.data.objects.remove(ob)
        cache[hair] = out
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    there = lambda x, y, z: (at[0] + (x * c + z * d) * size, at[1] + y * size, at[2] + (-x * d + z * c) * size)
    p = Piece("fan")
    faces = {}

    def add(key, fs):
        faces.setdefault(key, []).extend(fs)
    n, m = (12, 8) if near else (9, 6)
    H = 1.12
    head = [[Vector(rb.head_point(TAU * j / n + math.pi, i / m)) for j in range(n + 1)] for i in range(m + 1)]
    lo, hi = min(q.y for w in head for q in w), max(q.y for w in head for q in w)

    def uv(i, j):
        a = 360 * j / n + 180 - 360
        u, v = max(0.0, min(1.0, 0.5 + a / 200)), (head[i][min(j, n)].y - lo) / (hi - lo)
        return (3 + 0.02 + u * 0.96) / 8, 1 - (row + 1 - (0.02 + v * 0.96)) / 16
    mid = there(0, H, 0)
    add(skin, p.grid([[there(q.x, H + q.y, q.z) for q in w] for w in head], WHITE, uv=uv, out=mid, uv2=(own, 1.0)))
    vs, fs = cache[hair][70 if near else 40]
    bv = [p.bm.verts.new(U(there(q.x, H + q.y, q.z))) for q in vs]
    made = []
    for f in fs:
        try:
            made.append(p.bm.faces.new([bv[i] for i in f]))
        except ValueError:
            pass
    for f in made:
        for loop in f.loops:
            loop[p.uv].uv, loop[p.uv2].uv = (0.0005, 0.0005), (own, 1.0)
    add(hair_c, made)
    k = 10 if near else 7
    prof = [(0.10, 0.150, 0.130), (0.55, 0.156, 0.126), (0.74, 0.142, 0.112), (0.90, 0.050, 0.046)]
    body = p.grid([[there(rx * math.cos(TAU * j / k), y, rz * math.sin(TAU * j / k)) for j in range(k)] for y, rx, rz in prof], WHITE, around=True, out=there(0, 0.5, 0), uv2=(own, 0.5), uv=lambda i, j: (0.0005, 0.0005))
    add(shirt, body)
    for s in (-1, 1):
        e = p.egg(there(s * 0.23, 0.70, 0.17), (0.060 * size,) * 3, WHITE, None, around=6 if near else 5, along=4 if near else 3, uv2=(own, 2.0))
        for f in e:
            for loop in f.loops:
                loop[p.uv].uv = (0.0005, 0.0005)
        add(skin, e)
    keys = list(faces)
    for i, key in enumerate(keys):
        for f in faces[key]:
            f.material_index = i
            f.smooth = True
    which = [f.material_index for f in p.bm.faces]
    ob = p.finish()
    ob.data.materials.clear()
    for key in keys:
        ob.data.materials.append(stuff("Plain " + key, key, rough=0.9, spec=0.0))
    for f, i in zip(ob.data.polygons, which):
        f.material_index = i
    return [ob]


rough_fan.cache = {}


def crowd(rows, seed=1, cheer=0.5, spare=()):
    """rows: (x0, z0, x1, z1, y, how many, facing)."""
    r = random.Random(seed)
    k = 0
    for x0, z0, x1, z1, y, n, turn in rows:
        for i in range(n):
            t = (i + 0.5 + r.uniform(-0.22, 0.22)) / n
            k += 1
            if r.random() < 0.10:
                continue
            (fan if FINE else rough_fan)((x0 + (x1 - x0) * t, y, z0 + (z1 - z0) * t + r.uniform(-0.15, 0.15)), turn + r.uniform(-14, 14), seed * 1000 + k, cheer * r.choice([0, 0.2, 1, 1, 0.8]), r.uniform(0.88, 1.06))


# ---- things that grow

def round_tree(at, h=3.2, r=1.25, seed=0, leaf="#6DB955", trunk="#A9744B"):
    q = random.Random(seed)
    tube("trunk", [(at[0], at[1] - 0.1, at[2]), (at[0] + 0.05, at[1] + h * 0.35, at[2]), (at[0], at[1] + h * 0.72, at[2])], [0.13, 0.095, 0.07], stuff("Trunk", trunk, rough=0.9), 12)
    m = stuff("Leaves " + leaf, leaf, rough=0.85, spec=0.15)
    p = Piece("crown")
    for i in range(9):
        a, e = TAU * i / 8 + q.random(), q.uniform(-0.2, 0.5)
        d = 0.52 * r if i < 8 else 0.0
        p.egg((at[0] + d * math.cos(a), at[1] + h * 0.92 + e * r * 0.55 + (0.42 * r if i == 8 else 0), at[2] + d * math.sin(a)), (r * q.uniform(0.52, 0.66),) * 3, WHITE, around=20, along=14)
    ob = p.finish()
    mod = ob.modifiers.new("r", "REMESH")
    mod.mode, mod.voxel_size = "VOXEL", 0.10
    s = ob.modifiers.new("s", "SMOOTH")
    s.factor, s.iterations = 0.5, 6
    ob.data.shade_smooth()
    mod.use_smooth_shade = True
    return fewer(give(ob, m), 420)


def cypress(at, h=4.0, r=0.5, leaf="#4E9358"):
    return lathe("cypress", [(0.0, 0.10), (0.15, r * 0.75), (h * 0.22, r), (h * 0.5, r * 0.82), (h * 0.75, r * 0.52), (h * 0.93, r * 0.2), (h, 0.0005)], stuff("Leaves " + leaf, leaf, rough=0.9, spec=0.12), at, 20, sharp=None)


def palm(at, h=4.2, lean=(0.5, 0.0), seed=0):
    q = random.Random(seed)
    x, y, z = at
    pts = [(x + lean[0] * (t ** 1.7), y + h * t, z + lean[1] * (t ** 1.7)) for t in [i / 9 for i in range(10)]]
    tube("palm", pts, [0.17 - 0.07 * i / 9 + (0.018 if i % 2 else 0) for i in range(10)], stuff("Palm bark", "#C09368", rough=0.95), 14)
    top = Vector(pts[-1])
    m = stuff("Palm leaves", "#5DAE57", rough=0.75, spec=0.25)
    n = 10
    for i in range(n):
        a = TAU * i / n + q.uniform(-0.15, 0.15)
        L, droop = 1.55 * q.uniform(0.85, 1.1), q.uniform(0.75, 1.15)
        out, side = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        p = Piece("frond")
        rows = []
        for j in range(12):
            t = j / 11
            c = top + out * (L * t) + Vector((0, 0.55 * t * (1 - t) * 2.0 - droop * t ** 2.2, 0))
            w = 0.20 * math.sin(math.pi * min(1, t * 0.92 + 0.08)) ** 0.7 * (1 - 0.35 * (j % 2))
            rows.append([tuple(c - side * w + Vector((0, -w * 0.7, 0))), tuple(c), tuple(c + side * w + Vector((0, -w * 0.7, 0)))])
        p.grid(rows, WHITE, out=lambda mm: Vector((0, 0, 1)))
        thick(give(p.finish(), m), 0.012)
    for i in range(3):
        a = TAU * i / 3
        egg("coconut", tuple(top + Vector((0.12 * math.cos(a), -0.08, 0.12 * math.sin(a)))), (0.085,) * 3, stuff("Coconut", "#8A5B3A", rough=0.8), 14, 10)


def cloud(at, size, seed, mat):
    q = random.Random(seed)
    p = Piece("cloud")
    for i in range(7):
        t = (i / 6) * 2 - 1
        r = size * (0.42 - 0.20 * t * t) * q.uniform(0.85, 1.15)
        p.egg((at[0] + t * size, at[1] + r * 0.55, at[2] + q.uniform(-0.1, 0.1) * size), (r * 1.15, r, r), WHITE, around=22, along=14)
    ob = p.finish()
    mod = ob.modifiers.new("r", "REMESH")
    mod.mode, mod.voxel_size, mod.use_smooth_shade = "VOXEL", size * 0.06, True
    s = ob.modifiers.new("s", "SMOOTH")
    s.factor, s.iterations = 0.5, 5
    return fewer(give(ob, mat), 170)


def bulbs(a, b, sag, n, colours, glow=6.0, r=0.055, wire="#4A4152"):
    """A string of round lamps between two places."""
    A, B = Vector(a), Vector(b)
    at = lambda t: A.lerp(B, t) + Vector((0, -sag * 4 * t * (1 - t), 0))
    tube("wire", [tuple(at(i / 24)) for i in range(25)], 0.010, stuff("Wire", wire, rough=0.7), 6)
    for i in range(n):
        q = at((i + 0.5) / n)
        c = colours[i % len(colours)]
        egg("bulb", (q.x, q.y - r * 1.1, q.z), (r, r * 1.15, r), stuff("Bulb " + c, c, rough=0.3, glow=glow), 14, 10)


def bunting(a, b, sag, n, colours):
    A, B = Vector(a), Vector(b)
    at = lambda t: A.lerp(B, t) + Vector((0, -sag * 4 * t * (1 - t), 0))
    tube("wire", [tuple(at(i / 24)) for i in range(25)], 0.010, stuff("Cord", "#F7F1E6", rough=0.8), 6)
    for i in range(n):
        q0, q1 = at((i + 0.12) / n), at((i + 0.88) / n)
        c = colours[i % len(colours)]
        mid = (q0 + q1) / 2 + Vector((0, -0.30, 0))
        p = Piece("flag")
        p.grid([[tuple(q0), tuple(q1)], [tuple(mid + (q0 - q1) * 0.02), tuple(mid)]], WHITE)
        thick(give(p.finish(), stuff("Flag " + c, c, rough=0.85)), 0.008)
