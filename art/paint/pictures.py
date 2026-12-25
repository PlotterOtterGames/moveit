"""The character's pictures for marketing (run.sh --pictures [names] [--samples n]): posed from pal.blend, which it only reads.

    hero     it waves, on nothing (a transparent PNG)            poses    six poses in six paints, on nothing, one file each
    poster   16:9, it leaps and its hair draws a stroke of paint square   the same for a phone (1:1)          family   with Dino and Vishu!'s doll
    -> brand/pikturo/*.png; the name is put on by tools/paint/poster.py
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402

OUT = os.path.join(HERE, "..", "..", "brand", "pikturo")
BLUE, CORAL, SUN, GREEN, VIOLET, PINK, SKY = "#3C7DD2", "#F0654F", "#FFC93C", "#2FA84F", "#7B61FF", "#FF7EC8", "#31C6F4"
HAIR = "#5C3829"            # the colour her hair has in the game


def gpu(samples):
    p = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            p.compute_device_type = kind
            p.get_devices()
            if any(d.type == kind for d in p.devices):
                for d in p.devices:
                    d.use = d.type == kind
                bpy.context.scene.cycles.device = "GPU"
                break
        except TypeError:
            pass
    s = bpy.context.scene
    s.render.engine, s.cycles.samples, s.cycles.use_denoising = "CYCLES", samples, True


def lin(h):
    return (*[vk.lin(v) for v in vk.rgb(h)], 1.0)


def stuff(name, colour, rough=0.35, coat=0.3, rim=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = m.node_tree.nodes["Principled BSDF"]
    n.inputs["Base Color"].default_value, n.inputs["Roughness"].default_value, n.inputs["Coat Weight"].default_value = lin(colour), rough, coat
    return m


class Pal:
    """The character, finer than the game needs it: these pictures are looked at from close by."""

    def __init__(self):
        import numpy as np
        self.rig = bpy.data.objects["Pal"]
        for o in bpy.data.objects:
            if o.type != "MESH" or o.parent != self.rig:
                continue
            for m in o.modifiers:
                if m.type == "SUBSURF":
                    m.levels = m.render_levels = 3 if o.name != "Bristles" else 2
        # the hair: subdivided for good, and the paint's edge on it drawn again as one smooth line (in the corners of the cage it goes in steps)
        o = self.hair = bpy.data.objects["Bristles"]
        self.rig.data.pose_position = "REST"
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()), preserve_all_data_layers=True, depsgraph=bpy.context.evaluated_depsgraph_get())
        self.rig.data.pose_position = "POSE"
        o.data = me
        for m in [m for m in o.modifiers if m.type == "SUBSURF"]:
            o.modifiers.remove(m)
        for q in me.polygons:
            q.use_smooth = True
        a = me.color_attributes["Paint"]
        c = np.empty(len(a.data) * 4, np.float32)
        a.data.foreach_get("color", c)
        c = c.reshape(-1, 4)
        assert a.domain == "POINT"
        e = np.empty(len(me.edges) * 2, np.int64)
        me.edges.foreach_get("vertices", e)
        e = e.reshape(-1, 2)

        def smooth(x, times):
            n = np.bincount(e.ravel(), minlength=len(x)).astype(np.float32)
            for _ in range(times):
                t = np.bincount(e[:, 0], x[e[:, 1]], len(x)) + np.bincount(e[:, 1], x[e[:, 0]], len(x))
                x = 0.5 * x + 0.5 * t / np.maximum(n, 1)
            return x
        k = np.clip((smooth(c[:, 3].copy(), 46) - 0.5) / 0.16 + 0.5, 0, 1)
        self.wet = k * k * (3 - 2 * k)
        dry = c[:, 3] < 0.02
        cream = np.array(lin("#FFF1D6")[:3], np.float32)
        base = np.where(dry[:, None], c[:, :3], cream)
        self.dry = np.stack([smooth(base[:, i].copy(), 2) for i in range(3)], -1)

    def paint(self, colour):
        """The colour its hair is dipped in."""
        import numpy as np
        a = self.hair.data.color_attributes["Paint"]
        k = self.wet[:, None]
        c = np.concatenate([self.dry * (1 - k) + np.array(lin(colour)[:3], np.float32) * k, k], 1).astype(np.float32)
        a.data.foreach_set("color", c.ravel())
        self.hair.data.update()

    def bend(self, bone, axis, degrees, more=()):
        p = self.rig.pose.bones[bone]
        r = Matrix.Rotation(math.radians(degrees), 3, axis)
        for ax, d in more:
            r = Matrix.Rotation(math.radians(d), 3, ax) @ r
        m = p.bone.matrix_local.to_3x3()
        p.rotation_mode = "QUATERNION"
        p.rotation_quaternion = (m.inverted() @ r @ m).to_quaternion()

    def pose(self, right=-60, left=-60, bend_right=8, bend_left=8, hair=0, legs=(0, 0), splay=0, lean=0, turn=0, at=(0, 0, 0), face="open,smile", size=1.0, nod=0):
        """Arms in degrees over level (right: the viewer's right), hair and lean to the viewer's right."""
        for s, L, up, b in ((1, ".L", right, bend_right), (-1, ".R", left, bend_left)):      # (its left arm is on the viewer's right)
            self.bend("Arm" + L, "Y", -s * (up + 15), [("Z", s * -10)])
            self.bend("Fore" + L, "Y", -s * b)
        for b, k in (("Hair1", 0.22), ("Hair2", 0.36), ("Hair3", 0.50)):
            self.bend(b, "Y", hair * k)
        self.bend("Leg.L", "X", legs[0], [("Y", -splay)])
        self.bend("Leg.R", "X", legs[1], [("Y", splay)])
        self.rig.rotation_mode = "XYZ"
        self.rig.rotation_euler = (math.radians(nod), math.radians(lean), math.radians(turn))
        self.rig.location, self.rig.scale = at, (size,) * 3
        for o in bpy.data.objects:
            if o.name.startswith(("eyes", "mouth")):
                o.hide_set(False)
                o.hide_render = o.name.split()[1] not in face.split(",")
        bpy.context.view_layer.update()

    def tip(self):
        b = self.rig.pose.bones["Hair3"]
        return self.rig.matrix_world @ b.tail


def camera(at, to, height, w, h, lens=85):
    s = bpy.context.scene
    c = s.camera or bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    if not s.camera:
        s.collection.objects.link(c)
        s.camera = c
    c.data.lens, c.data.sensor_height, c.data.sensor_fit = lens, 24, "VERTICAL"
    d = (Vector(at) - Vector(to)).normalized() * height / (24 / lens)
    c.location = Vector(to) + d
    c.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = w, h, 100


def shoot(name, clear=False):
    s = bpy.context.scene
    s.render.film_transparent = clear
    s.render.image_settings.color_mode = "RGBA" if clear else "RGB"
    s.render.filepath = os.path.abspath(os.path.join(OUT, name + ".png"))
    bpy.ops.render.render(write_still=True)
    print("PICTURE", name)


WALL = 0.42


def floor(colour, size=40):
    """A floor that runs up into the wall behind it (one colour, a round corner)."""
    r_ = 0.55
    pts = [(-9, 0)] + [(WALL - r_ + r_ * math.sin(a * math.pi / 32), r_ - r_ * math.cos(a * math.pi / 32)) for a in range(17)] + [(WALL, 14)]
    v = [(x, y, z) for y, z in pts for x in (-size / 2, size / 2)]
    f = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(pts) - 1)]
    me = bpy.data.meshes.new("Floor")
    me.from_pydata(v, [], f)
    for p in me.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new("Floor", me)
    me.materials.append(stuff("Floor", colour, 0.85, 0.0))
    bpy.context.scene.collection.objects.link(o)
    return o


def catmull(pts, n):
    out = []
    P = [2 * Vector(pts[0]) - Vector(pts[1])] + [Vector(p) for p in pts] + [2 * Vector(pts[-1]) - Vector(pts[-2])]
    for i in range(1, len(P) - 2):
        a, b, c, d = P[i - 1:i + 3]
        for k in range(n):
            t = k / n
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [P[-2]]


def stroke(name, pts, colour, wide=0.42, dry=0.30, seed=4):
    """A brush stroke of thick paint on the wall (x, z): the bristles' ridges along it, a dry, streaky beginning, a round wet end."""
    import random
    q = random.Random(seed)
    way = catmull([(x, 0, z) for x, z in pts], 40)
    n, m = len(way), 72
    ridge = [q.random() for _ in range(m)]
    ridge = [0.25 * ridge[j - 1] + 0.5 * ridge[j] + 0.25 * ridge[(j + 1) % m] for j in range(m)]
    ragged = [q.uniform(0, 1) for _ in range(m)]
    long_ = sum((way[i + 1] - way[i]).length for i in range(n - 1))
    v, keep, at = [], [], 0.0
    for i, p in enumerate(way):
        t = (way[min(i + 1, n - 1)] - way[max(i - 1, 0)]).normalized()
        side = Vector((-t.z, 0, t.x))
        k = at / long_
        left = (long_ - at) / (wide * 0.5)
        w = wide * (1 - 0.06 * math.sin(k * 9)) * (math.sqrt(max(0.0, 1 - (1 - left) ** 2)) if left < 1 else 1)
        for j in range(m):
            u = 2 * j / (m - 1) - 1
            edge = (1 - abs(u) ** 6) ** 0.5
            wet = 0.5 + 0.5 * min(1, k / dry)
            h = 0.004 + edge * (0.012 + 0.030 * ridge[j]) * wet + 0.010 * edge * max(0, 1 - left)
            v.append(p + side * u * w * 0.5 + Vector((0, WALL - 0.002 - h, 0)))
            keep.append(k > dry * (1 - ridge[j]) * (0.35 + 0.65 * ragged[j]) * (1.25 if abs(u) > 0.8 else 0.9))
        if i < n - 1:
            at += (way[i + 1] - p).length
    f = []
    for i in range(n - 1):
        for j in range(m - 1):
            c = (i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j)
            if all(keep[x] for x in c):
                f.append(c)
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in v], [], f)
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(stuff(name, colour, 0.34, 0.35))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def drops(at, colour, seed, n=7, r=0.05, spread=0.4):
    import random
    q = random.Random(seed)
    m = stuff("Drop", colour, 0.25, 0.6)
    for _ in range(n):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=r * q.uniform(0.35, 1.0), location=[at[i] + q.uniform(-spread, spread) * (0.5 if i == 1 else 1) for i in range(3)])
        o = bpy.context.object
        for p in o.data.polygons:
            p.use_smooth = True
        o.data.materials.append(m)


def lights(big=1.0):
    import look
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    look.light("Key", (-3.0 * big, -3.6 * big, 4.4 * big), 2.2 * big, 230 * big * big, (1.0, 0.96, 0.90))
    f = look.light("Fill", (3.6 * big, -3.2 * big, 2.0 * big), 3.2 * big, 60 * big * big, (0.92, 0.95, 1.0))
    f.visible_glossy = False                        # (one lamp mirrored in the eyes is enough)
    look.light("Rim", (2.0 * big, 2.2, 3.4 * big), 1.6 * big, 130 * big * big, (1.0, 0.97, 0.92))


POSES = {
    "wave": (CORAL, dict(right=58, bend_right=34, left=-58, hair=8, lean=3, face="open,grin")),
    "paints": (SUN, dict(right=10, left=34, hair=-22, lean=-38, legs=(24, -22), splay=6, at=(0.35, 0, 0.12), face="open,oh")),
    "cheers": (GREEN, dict(right=56, left=56, bend_right=12, bend_left=12, hair=-6, legs=(30, 12), splay=10, at=(0, 0, 0.14), face="happy,grin")),
    "proud": (VIOLET, dict(right=-38, left=-38, bend_right=-62, bend_left=-62, hair=14, lean=-3, turn=-14, face="shut,smile")),
    "surprised": (SKY, dict(right=22, left=22, bend_right=58, bend_left=58, hair=-16, face="open,oh")),
    "runs": (PINK, dict(right=24, left=-30, bend_right=30, bend_left=30, hair=-34, lean=13, legs=(-44, 40), turn=30, at=(0, 0, 0.05), face="open,grin")),
}


def scene(samples, sky="#F6E3B4", light_=0.75):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "pal.blend"))
    s = bpy.context.scene
    s.view_settings.view_transform = "Standard"
    n = s.world.node_tree.nodes["Background"]
    n.inputs[0].default_value, n.inputs[1].default_value = lin(sky), light_
    gpu(samples)
    lights()
    return Pal()


def hero(a):
    p = scene(a.samples)
    p.paint(CORAL)
    p.pose(**POSES["wave"][1])
    camera((-0.45, -3, 1.05), (0.03, 0, 0.60), 1.42, 1800 * a.percent // 100, 2100 * a.percent // 100)
    shoot("pikturo-hero", True)


def poses(a):
    p = scene(a.samples)
    for name, (colour, q) in POSES.items():
        p.paint(colour)
        p.pose(**q)
        camera((-0.45, -3, 1.05), (0.0, 0, 0.64), 1.62, 1200 * a.percent // 100, 1200 * a.percent // 100)
        shoot("pikturo-pose-" + name, True)


def leap(a, name, w, h, to, height, colour=CORAL):
    p = scene(a.samples, "#FFF3DC", 0.55)
    floor("#F1DCB0")
    lights(1.35)
    p.paint(colour)
    p.pose(right=24, left=50, bend_right=20, bend_left=14, hair=-26, lean=-30, legs=(34, -26), splay=8, turn=-8, at=(0.78, 0.0, 0.40), face="open,grin", nod=-9)
    t = p.tip()
    stroke("Stroke", [(-2.62, 0.72), (-2.20, 1.22), (-1.72, 0.86), (-1.30, 0.66), (-0.98, 1.20), (-0.62, 1.86), (-0.12, 1.90), (t.x + 0.02, t.z + 0.02)], colour)
    drops((-0.30, WALL - 0.02, 1.25), colour, 3, 6, 0.045, 0.22)
    drops((-1.75, WALL - 0.02, 1.62), colour, 5, 5, 0.05, 0.24)
    camera((0.1, -6, 1.9), to, height, w * a.percent // 100, h * a.percent // 100, 70)
    shoot(name)


def bring(path, names, height, at, turn, action=None, frame=0):
    """A character of another game out of its own file (only read): its collections, made this tall and stood here."""
    before = set(bpy.data.objects)
    with bpy.data.libraries.load(path) as (there, here):
        here.collections = [n for n in there.collections if n in names]
        here.actions = [n for n in there.actions if n == action]
    for c in here.collections:
        bpy.context.scene.collection.children.link(c)
    new = [o for o in bpy.data.objects if o not in before]
    rig = next((o for o in new if o.type == "ARMATURE"), None)
    if rig and action:
        rig.animation_data_create()
        rig.animation_data.action = here.actions[0]
        if here.actions[0].slots:
            rig.animation_data.action_slot = here.actions[0].slots[0]
        bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()
    lo, hi = [1e9] * 3, [-1e9] * 3
    deps = bpy.context.evaluated_depsgraph_get()
    for o in new:
        if o.type != "MESH" or o.hide_render:
            continue
        e = o.evaluated_get(deps)
        for c in e.bound_box:
            q = e.matrix_world @ Vector(c)
            lo, hi = [min(a, b) for a, b in zip(lo, q)], [max(a, b) for a, b in zip(hi, q)]
    k = height / (hi[2] - lo[2])
    hold = bpy.data.objects.new("Holds " + names[0], None)
    bpy.context.scene.collection.objects.link(hold)
    for o in new:
        if o.parent is None:
            o.parent = hold
    middle = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]))
    hold.matrix_world = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Scale(k, 4) @ Matrix.Translation(-middle)
    print("BROUGHT", names, [round(b - a, 2) for a, b in zip(lo, hi)])
    return new


def the_doll(height, at, turn):
    """Vishu!'s doll, out of her file (only read) and posed as her own pictures are (art/dress/look.py): an arm up."""
    import importlib.util
    dress = os.path.join(HERE, "..", "dress")
    sys.path.insert(0, dress)
    spec = importlib.util.spec_from_file_location("dress_look", os.path.join(dress, "look.py"))
    dl = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(dl)
    before = set(bpy.data.objects)
    dl._build(["@doll", "@dollhair"])
    obs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in obs:
        if o.name.startswith("dollhair"):
            o["item"] = "dollhair"
    dl.tint({"dollhair": HAIR})
    j = dl.ties.person(doll=True, lu=0.30, lf=0.16, ru=2.35, rf=2.75)
    M = dl.ties.bones(j, yaw=0.0, wide_s=0.335, wide_h=0.215, head_scale=dl.ties.DOLL_HEAD)
    hold = bpy.data.objects.new("Holds the doll", None)
    bpy.context.scene.collection.objects.link(hold)
    made = []
    for o in obs:
        o.hide_render = True
        if o.name.startswith("body for") or (o.get("shows") and o.name not in ("doll.eyes open", "doll.mouth grin")):
            continue
        c = dl.pose(o, M)
        c.hide_render = False
        made.append(c)
    z = [v.co.z for c in made for v in c.data.vertices]
    top = max(v.co.z for c in made for v in c.data.vertices if abs(v.co.x) < 0.25)
    k = height / (top - min(z))
    for c in made:
        c.parent = hold
    hold.matrix_world = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Scale(k, 4) @ Matrix.Translation(Vector((0, 0, -min(z))))
    print("BROUGHT the doll", len(made), round(top - min(z), 2))


def family(a):
    p = scene(a.samples, "#FFF3DC", 0.55)
    floor("#F1DCB0")
    lights(1.45)
    p.paint(CORAL)
    p.pose(right=52, left=-46, bend_right=30, bend_left=10, hair=8, lean=2, turn=0, at=(0.0, -0.70, 0), face="open,grin", size=1.04)
    art = os.path.join(HERE, "..")
    bring(os.path.join(art, "vrapo", "vrapo.blend"), ["Dino"], 1.58, (-0.93, -0.35, 0), a.dino, "Cheer", 12)
    the_doll(1.58, (0.86, -0.55, 0), a.doll)
    camera((0.0, -6, 1.75), (0, 0, 0.80), 2.28, 1920 * a.percent // 100, 1080 * a.percent // 100, 70)
    shoot("tundu-family")


PICTURES = {"hero": hero, "poses": poses, "poster": lambda a: leap(a, "pikturo-poster", 1920, 1080, (-0.80, 0, 1.10), 2.36),
            "family": family,
            "square": lambda a: leap(a, "pikturo-square", 1080, 1080, (-0.20, 0, 1.42), 3.05)}

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("names", nargs="*", default=list(PICTURES))
    ap.add_argument("--samples", type=int, default=160)
    ap.add_argument("--percent", type=int, default=100)
    ap.add_argument("--dino", type=float, default=20)
    ap.add_argument("--doll", type=float, default=-12)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    os.makedirs(OUT, exist_ok=True)
    for n in a.names or PICTURES:
        PICTURES[n](a)
