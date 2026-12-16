"""Shpata!'s Speed Slice things as code (Blender 5.1, headless), 2026-12-08: what drops onto the stand between the two
fighters to be cut, our own: a watermelon, a melon, an orange, an apple, a pumpkin, a pineapple, a cake, a round loaf, a
cheese wheel, a log, a candle and an egg, and the stand they sit on. Like the places (places.py) there are no textures:
every vertex carries its colour, baked occlusion in its alpha and uv0 = (0, glow) for Tundu/Place. Each thing is a
closed body standing on the origin (Unity coordinates through kit.U: x right, y up, z ahead) so the game can cut it open
along any plane at runtime (MeshSlicer: the cut face takes the thing's inside colours, SliceView.Inside).

    blender --background --factory-startup --python art/sword/slice.py -- [--ao] [--preview] [--export]

--export writes Assets/Games/Sword/Resources/Slice.fbx (Slice_<Thing>, Slice_Stand) and art/sword/slice.json (triangles and
vertices of each); --preview renders the line-up into art/sword/previews/slice_*.png (gitignored).
"""

import json
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector
from mathutils.noise import noise

HERE = os.path.dirname(os.path.abspath(__file__))
for sub in ("tools", "runner", "boxing"):
    p = os.path.join(HERE, "..", sub)
    if p not in sys.path:
        sys.path.insert(0, p)
import bpy  # noqa: E402
import tundu_art as ta  # noqa: E402
import kit  # noqa: E402
from kit import Build, U, mix  # noqa: E402
from arena import UP, ball, box, cyl  # noqa: E402

# in Resources: the game loads the things by name (Resources.Load<Mesh>("Slice"))
UNITY_ART = os.path.join(ta.REPO, "unity", "MoveItGames", "Assets", "Games", "Sword", "Resources")
STAND_TOP = 0.72      # the stand's top above the platform (the game puts a thing's origin there)


def shaped(c, radii, f=None, segs=28, rings=18):
    """A ball of radii (x, y, z: Unity) round c whose radius is scaled by f(azimuth, up) (up -1 .. 1, azimuth round y)."""
    def make(bm):
        geom = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
        for v in geom["verts"]:
            q = v.co   # Blender: z up
            if f is not None:
                az = math.atan2(q.y, q.x)
                k = f(az, max(-1.0, min(1.0, q.z)))
                v.co = q * k
        m = Matrix.Translation(U(*c)) @ Matrix.Diagonal((radii[0], radii[2], radii[1], 1.0))
        bmesh.ops.transform(bm, matrix=m, verts=geom["verts"])
    return make


def leaf(base, direction, length, width, colour_up=(0, 1, 0)):
    """A small flat leaf (a closed thin lens) from base along direction (Unity)."""
    def make(bm):
        d = Vector(direction).normalized()
        side = d.cross(Vector(colour_up)).normalized()
        if side.length < 1e-4:
            side = Vector((1, 0, 0))
        up = side.cross(d).normalized()
        pts_top, pts_bot = [], []
        n = 6
        for i in range(n + 1):
            t = i / n
            w = width * math.sin(math.pi * t)
            pts_top.append((t, w))
        verts_a, verts_b = [], []
        for t, w in pts_top:
            p = Vector(base) + d * length * t
            verts_a.append(bm.verts.new(U(*(p + side * w + up * 0.006))))
            verts_b.append(bm.verts.new(U(*(p - side * w + up * 0.006))))
        under_a = [bm.verts.new(U(*(Vector(base) + d * length * t + side * w * 0.9 - up * 0.006))) for t, w in pts_top]
        under_b = [bm.verts.new(U(*(Vector(base) + d * length * t - side * w * 0.9 - up * 0.006))) for t, w in pts_top]
        for i in range(n):
            for quad in ((verts_a[i], verts_a[i + 1], verts_b[i + 1], verts_b[i]),
                         (under_b[i], under_b[i + 1], under_a[i + 1], under_a[i]),
                         (verts_a[i], under_a[i], under_a[i + 1], verts_a[i + 1]),
                         (verts_b[i + 1], under_b[i + 1], under_b[i], verts_b[i])):
                try:
                    bm.faces.new(quad)
                except ValueError:
                    pass
    return make


def stripes(base, stripe, count, sharp=3.0, wobble=0.35, seed=0.0, axis="y"):
    """Stripes round an axis (a watermelon's), wobbling."""
    off = Vector((seed, seed * 1.3, seed * 0.7))

    def rule(p, n):
        q = UP(p)
        if axis == "y":
            az = math.atan2(q.z, q.x)
        else:
            az = math.atan2(q.z, q.y)
        s = math.cos(az * count + wobble * noise(q * 6.0 + off) * 3.0)
        t = max(0.0, min(1.0, (s - 0.1) * sharp))
        return mix(base, stripe, t)
    return rule


def speckle(base, dot, scale=22.0, amount=0.25, seed=0.0, threshold=0.55):
    off = Vector((seed, seed * 2.1, seed * 0.4))

    def rule(p, n):
        q = UP(p)
        v = noise(q * scale + off)
        return mix(base, dot, amount if v > threshold else 0.0)
    return rule


def grain(a, b, freq=6.0, seed=0.0):
    off = Vector((seed * 1.9, seed, seed * 2.7))

    def rule(p, n):
        return mix(a, b, 0.5 + 0.5 * noise(UP(p) * freq + off))
    return rule


# ------------------------------------------------------------------------------------------------- the things

def watermelon(coll):
    B = Build("Slice_Watermelon")
    B.ao = 0.3
    B.add(shaped((0, 0.2, 0), (0.26, 0.2, 0.2), lambda az, up: 1.0 + 0.02 * math.cos(up * 7)),
          stripes("#3E9A3A", "#1E5E2A", 9, seed=1.0, axis="x"))
    B.add(cyl((0.25, 0.2, 0), 0.016, 0.06, 6, axis=(1.0, 0.25, 0.0)), "#6B5A2A")
    return B.to_object(coll)


def melon(coll):
    B = Build("Slice_Melon")
    B.ao = 0.3
    # a yellow melon with faint green ribs (the summer market's)
    B.add(shaped((0, 0.17, 0), (0.22, 0.16, 0.18), lambda az, up: 1.0 + 0.025 * math.cos(az * 12)),
          stripes("#F6CF3E", "#B8B83A", 12, sharp=1.3, wobble=0.12, seed=4.0, axis="x"))
    B.add(cyl((0, 0.33, 0), 0.015, 0.05, 6), "#7A6A2E")
    return B.to_object(coll)


def orange(coll):
    B = Build("Slice_Orange")
    B.ao = 0.25
    B.add(shaped((0, 0.16, 0), (0.165, 0.16, 0.165), lambda az, up: 1.0 + 0.012 * noise(Vector((az * 3, up * 4, 0)) * 3.0)),
          speckle("#FF9A1E", "#E8740E", scale=30.0, amount=0.5, threshold=0.4))
    B.add(cyl((0, 0.315, 0), 0.012, 0.03, 6), "#5A7A2A")
    B.add(leaf((0.0, 0.335, 0.0), (0.7, 0.35, 0.3), 0.09, 0.03), "#3E9A3A")
    return B.to_object(coll)


def apple(coll):
    B = Build("Slice_Apple")
    B.ao = 0.25
    # a dip at the top, rounder shoulders
    B.add(shaped((0, 0.15, 0), (0.17, 0.155, 0.17), lambda az, up: 1.0 - 0.18 * max(0.0, up) ** 6 + 0.04 * max(0.0, up)),
          lambda p, n: mix(mix("#E8302A", "#B81E2A", 0.5 + 0.5 * noise(UP(p) * 7.0)), "#FFD24A", max(0.0, 0.35 - UP(p).y) * 0.9))
    B.add(cyl((0, 0.28, 0), 0.01, 0.08, 6, axis=(0.15, 1.0, 0.0)), "#5A3A22")
    B.add(leaf((0.012, 0.34, 0.0), (0.8, 0.3, -0.3), 0.1, 0.035), "#4EB04A")
    return B.to_object(coll)


def pumpkin(coll):
    B = Build("Slice_Pumpkin")
    B.ao = 0.35

    def ribs(az, up):
        return (1.0 - 0.07 * (1.0 - abs(math.cos(az * 5.0))) ** 0.5) * (1.0 - 0.15 * max(0.0, abs(up)) ** 8)
    B.add(shaped((0, 0.17, 0), (0.25, 0.17, 0.25), ribs, segs=40), stripes("#FF8A1E", "#E8640E", 10, sharp=1.5, wobble=0.05, seed=2.0))
    B.add(cyl((0, 0.3, 0), 0.03, 0.09, 7, r_top=0.022, axis=(0.2, 1.0, 0.0)), "#5A6A2A")
    return B.to_object(coll)


def pineapple(coll):
    B = Build("Slice_Pineapple")
    B.ao = 0.3

    def diamonds(p, n):
        q = UP(p)
        az = math.atan2(q.z, q.x)
        a = math.sin(az * 8 + q.y * 30.0)
        b = math.sin(az * 8 - q.y * 30.0)
        k = 1.0 if a * b > 0.55 else 0.0
        return mix(mix("#E8B23A", "#C8862A", 0.5 + 0.5 * noise(q * 6.0)), "#7A5A22", 0.6 * k)
    B.add(shaped((0, 0.2, 0), (0.15, 0.2, 0.15)), diamonds)
    rnd = random.Random(3)
    for i in range(9):
        a = 2 * math.pi * i / 9 + rnd.uniform(-0.2, 0.2)
        tilt = 0.35 + 0.25 * (i % 3) / 2
        d = (math.cos(a) * tilt, 1.0, math.sin(a) * tilt)
        B.add(leaf((0.0, 0.37, 0.0), d, 0.2 + 0.06 * rnd.random(), 0.035), mix("#2E8A3A", "#5AC04A", rnd.random()))
    return B.to_object(coll)


def cake(coll):
    B = Build("Slice_Cake")
    B.ao = 0.3
    # the sponge, the icing over its top with drips down its side, cream dots, a strawberry
    def icing(p, n):
        q = UP(p)
        az = math.atan2(q.z, q.x)
        drip = 0.17 - 0.035 * max(0.0, math.cos(az * 7.0)) ** 3 - 0.01 * (0.5 + 0.5 * math.cos(az * 13.0))
        return "#FF8AB8" if q.y > drip else mix("#F7D9A0", "#E8B878", 0.5 + 0.5 * noise(q * 9.0))
    B.add(cyl((0, 0.0, 0), 0.2, 0.22, 36), lambda p, n: kit.rgb(icing(p, n)) if isinstance(icing(p, n), str) else icing(p, n))
    for i in range(8):
        a = 2 * math.pi * i / 8
        B.add(ball((math.cos(a) * 0.16, 0.235, math.sin(a) * 0.16), 0.03, segs=8, rings=6), "#FFF6EE")
    B.add(shaped((0, 0.27, 0), (0.05, 0.055, 0.05), lambda az, up: 1.0 - 0.3 * max(0.0, -up) ** 2, segs=12, rings=8),
          speckle("#E8302A", "#FFE08A", scale=40.0, amount=0.8, threshold=0.6))
    B.add(leaf((0.0, 0.32, 0.0), (0.6, 0.2, 0.4), 0.05, 0.02), "#3E9A3A")
    return B.to_object(coll)


def bread(coll):
    B = Build("Slice_Bread")
    B.ao = 0.3

    def crust(p, n):
        q = UP(p)
        score = 1.0 if abs(math.sin(q.x * 18.0 + q.z * 6.0)) < 0.14 and q.y > 0.13 else 0.0
        c = mix("#C8782E", "#8A4A1E", 0.4 + 0.4 * noise(q * 8.0) - 0.4 * max(0.0, q.y - 0.12) * 4)
        return mix(c, "#F2D08A", 0.7 * score)
    B.add(shaped((0, 0.11, 0), (0.24, 0.13, 0.2), lambda az, up: 1.0 - 0.25 * max(0.0, -up) ** 4), crust)
    return B.to_object(coll)


def cheese(coll):
    B = Build("Slice_Cheese")
    B.ao = 0.3
    B.add(cyl((0, 0.0, 0), 0.21, 0.15, 36), lambda p, n: mix("#FFD25A", "#F2B83A", 0.5 + 0.5 * noise(UP(p) * 6.0))
          if abs(n.z) > 0.6 else mix("#E8A82A", "#C8882A", 0.5 + 0.5 * noise(UP(p) * 9.0)))
    for i, (x, z) in enumerate(((0.08, 0.05), (-0.06, -0.08), (-0.1, 0.07))):
        B.add(ball((x, 0.152, z), (0.025, 0.006, 0.025), segs=8, rings=4), "#E8B23A")
    return B.to_object(coll)


def tube_x(x0, x1, cy, r, segs=24, rings=8, end_rings=4):
    """A closed log along Unity x: its bark in rings along it, each end a disc of rings of its own (its own vertices at
    the edge: the bark's colour and the end's stay crisp)."""
    def make(bm):
        def P(x, a, rr):
            return bm.verts.new(U(x, cy + math.cos(a) * rr, math.sin(a) * rr))
        rows = [[P(x0 + (x1 - x0) * j / rings, 2 * math.pi * i / segs, r * (1.0 + 0.03 * math.sin(i * 2.3 + j)))
                 for i in range(segs)] for j in range(rings + 1)]
        for j in range(rings):
            for i in range(segs):
                bm.faces.new((rows[j][i], rows[j][(i + 1) % segs], rows[j + 1][(i + 1) % segs], rows[j + 1][i]))
        for x, flip in ((x0, True), (x1, False)):
            discs = [[P(x, 2 * math.pi * i / segs, r * (1.0 - k / end_rings)) for i in range(segs)] for k in range(end_rings)]
            centre = bm.verts.new(U(x, cy, 0.0))
            for k in range(end_rings - 1):
                for i in range(segs):
                    q = (discs[k][i], discs[k + 1][i], discs[k + 1][(i + 1) % segs], discs[k][(i + 1) % segs])
                    bm.faces.new(q[::-1] if flip else q)
            for i in range(segs):
                t = (discs[-1][i], centre, discs[-1][(i + 1) % segs])
                bm.faces.new(t[::-1] if flip else t)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return make


def log(coll):
    B = Build("Slice_Log")
    B.ao = 0.3

    def bark(p, n):
        q = UP(p)
        ridge = math.sin(math.atan2(q.z, q.y - 0.13) * 14.0 + 3.0 * noise(q * 4.0))
        return mix("#7A4E2E", "#4A2E1E", 0.5 + 0.5 * ridge)

    def ends(p, n):
        q = UP(p)
        r = math.hypot(q.y - 0.13, q.z)
        return mix("#E8C88A", "#C8985A", 0.5 + 0.5 * math.cos(r * 110.0))
    # the bark and the two ends as separate parts (each its own colour rule)
    B.add(tube_x(-0.25, 0.25, 0.13, 0.13), lambda p, n: ends(p, n) if abs(UP(p).x) > 0.2499 and math.hypot(UP(p).y - 0.13, UP(p).z) < 0.128 else bark(p, n))
    B.add(cyl((0.05, 0.2, 0.08), 0.03, 0.08, 7, axis=(0.3, 0.8, 0.5)), "#5A3A22")
    B.add(leaf((0.12, 0.26, 0.15), (0.5, 0.7, 0.3), 0.07, 0.025), "#4EB04A")
    return B.to_object(coll)


def candle(coll):
    B = Build("Slice_Candle")
    B.ao = 0.25
    B.add(cyl((0, 0.0, 0), 0.075, 0.36, 22), lambda p, n: mix("#FFF2DC", "#F2D8B8", 0.5 + 0.5 * noise(UP(p) * 7.0)))
    rnd = random.Random(5)
    for i in range(6):
        a = 2 * math.pi * i / 6 + rnd.uniform(-0.3, 0.3)
        h = 0.06 + rnd.random() * 0.08
        B.add(cyl((math.cos(a) * 0.072, 0.36 - h, math.sin(a) * 0.072), 0.018, h + 0.01, 7, r_top=0.022), "#FFF6E8")
    B.add(cyl((0, 0.36, 0), 0.006, 0.035, 5), "#2A2220")
    # the flame: a glowing drop (uv0.y glow)
    B.add(shaped((0, 0.425, 0), (0.028, 0.045, 0.028), lambda az, up: 1.0 - 0.6 * max(0.0, up) ** 1.5, segs=10, rings=8),
          lambda p, n: mix("#FFF2A0", "#FF9A2A", max(0.0, min(1.0, (UP(p).y - 0.39) / 0.08))), glow=1.0)
    return B.to_object(coll)


def egg(coll):
    B = Build("Slice_Egg")
    B.ao = 0.25
    B.add(shaped((0, 0.2, 0), (0.15, 0.2, 0.15), lambda az, up: 1.0 - 0.14 * max(0.0, up) ** 1.4 + 0.06 * max(0.0, -up)),
          speckle("#FFF4E2", "#D8B48A", scale=26.0, amount=0.55, threshold=0.62))
    return B.to_object(coll)


def stand(coll):
    """A turned wooden pedestal: a foot, a column with gold bands, the round top the things sit on (STAND_TOP)."""
    B = Build("Slice_Stand")
    B.ao = 0.6
    wood = lambda p, n: mix("#9A5E32", "#6E3E22", 0.5 + 0.5 * noise(UP(p) * Vector((3.0, 12.0, 3.0))))
    B.add(cyl((0, 0.0, 0), 0.24, 0.06, 24, r_top=0.2), wood)
    B.add(cyl((0, 0.06, 0), 0.07, STAND_TOP - 0.12, 16, r_top=0.055), wood)
    for y in (0.1, STAND_TOP - 0.1):
        B.add(cyl((0, y, 0), 0.085, 0.03, 16), "#E8B83A")
    B.add(cyl((0, STAND_TOP - 0.07, 0), 0.12, 0.04, 22, r_top=0.26), wood)
    B.add(cyl((0, STAND_TOP - 0.03, 0), 0.27, 0.03, 28), lambda p, n: mix("#B87A42", "#8A5430", 0.5 + 0.5 * noise(UP(p) * 9.0)))
    return B.to_object(coll)


THINGS = (watermelon, melon, orange, apple, pumpkin, pineapple, cake, bread, cheese, log, candle, egg)


def objects():
    coll = bpy.data.collections.get("Slice")
    return [o for o in coll.objects if o.type == "MESH"] if coll else []


def build():
    ta.clear_scene()
    coll = ta.collection("Slice")
    made = [f(coll) for f in THINGS] + [stand(coll)]
    return [o.name for o in made]


def bake_ao():
    return kit.bake_ao(objects(), samples=24)


def export():
    objs = objects()
    for o in objs:
        o.location = (0, 0, 0)
    path = kit.export_fbx(objs, os.path.join(UNITY_ART, "Slice.fbx"))
    info = {o.name: {"tris": ta.tri_count(o), "verts": len(o.data.vertices)} for o in objs}
    with open(os.path.join(HERE, "slice.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, indent=1)
    return path


def preview():
    out_dir = os.path.join(HERE, "previews")
    os.makedirs(out_dir, exist_ok=True)
    objs = objects()
    things = [o for o in objs if o.name != "Slice_Stand"]
    for i, o in enumerate(things):
        o.location = U((i % 6 - 2.5) * 0.65, 0.0, (i // 6) * 0.7)
    st = bpy.data.objects.get("Slice_Stand")
    if st:
        st.location = U(-2.2, 0.0, -1.0)
    kit.sun(rotation_deg=(48, 0, 155))
    kit.world_colour("#8CCBFF")
    kit.camera("SliceCam", U(0.0, 1.6, -3.4), U(0.0, 0.15, 0.4), fov_v_deg=40.0)
    path = kit.render(os.path.join(out_dir, "slice_things.png"), res=(1600, 900))
    for o in objs:
        o.location = (0, 0, 0)
    return [path]


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    print("[slice] built", build())
    if "--ao" in args:
        print("[slice] ao", bake_ao())
    if "--preview" in args:
        print("[slice] preview", preview())
    if "--export" in args:
        print("[slice] exported", export())
