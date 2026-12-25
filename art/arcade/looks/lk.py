"""Tools for the three pictures Lunapark!'s new look is chosen from (2026-12-25; Blender 5.1, headless). Blender's axes: x right, y away from the viewer, z up, metres.
Things are made with Vrapo!'s painted cages (art/vrapo/vk.py; those are written in Unity's axes: x right, y up, z toward the viewer) and people, Dino, plants come out of the other games' own .blend files (only read)."""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.noise import noise

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.abspath(os.path.join(HERE, "..", ".."))
for f in ("vrapo", "ring", "volley"):
    sys.path.append(os.path.join(ART, f))
import vk  # noqa: E402
import plants  # noqa: E402
from vk import Cage, ease, mix, ramp, rgb, spot  # noqa: E402

TAU = math.tau
V = Vector
CREAM, CORAL, SUN, TEAL, SKY, INK, GRASS = "#FFF6E3", "#F4604F", "#FFC93C", "#2FB5AC", "#4DB2F0", "#2E2440", "#7CC95A"
vk.COLOURS.update({"Cream": CREAM, "Coral": CORAL, "Sun": SUN, "Teal": TEAL, "Sky": SKY, "Ink": INK, "Plum": "#5B3A66", "Steel": "#DCE6EC", "Rubber": "#3B3348", "Wood": "#C68A55", "Pink": "#FF9DB8", "Violet": "#8E7DEB", "White": "#FFFFFF",
                   "Leaf": "#5FB24F", "Eye": "#231A2E", "Glint": "#FFFFFF", "Nose": "#FF7F92", "Tooth": "#FFFDF4", "Straw": "#F0C46A"})


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def lin(c):
    return tuple(vk.lin(v) for v in (vk.rgb(c) if isinstance(c, str) else c))


def smooth(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def at(o, x=0, y=0, z=0, turn=0.0, size=1.0, tilt=0.0, lean=0.0):
    """turn: round the upright; tilt: its top toward the viewer; lean: its top to the right."""
    s = Matrix.Diagonal((*((size,) * 3 if isinstance(size, (int, float)) else size), 1))
    o.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(lean), 4, "Y") @ Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Rotation(math.radians(turn), 4, "Z") @ s
    return o


def twin(o, *a, **k):
    n = bpy.data.objects.new(o.name + " again", o.data)
    for m in o.modifiers:
        q = n.modifiers.new(m.name, m.type)
        if m.type == "SUBSURF":
            q.levels, q.render_levels = m.levels, m.render_levels
    bpy.context.scene.collection.objects.link(n)
    return at(n, *a, **k)


# ------------------------------------------------------------------------------------------------ out of the other games

LIB = {}


def lib(name, file="vrapo/vrapo.blend"):
    """One object of another game (a plant, a cloud), once; use twin() for more of them."""
    k = file + name
    if k not in LIB:
        with bpy.data.libraries.load(os.path.join(ART, file)) as (a, b):
            b.objects = [name]
        o = b.objects[0]
        o.parent = None
        bpy.context.scene.collection.objects.link(o)
        o.matrix_world = Matrix.Translation((0, 0, -500))
        o.hide_render = False
        LIB[k] = o
    return LIB[k]


def grow(name, x, y, z, turn=0.0, size=1.0, file="vrapo/vrapo.blend", **k):
    return twin(lib(name, file), x, y, z, turn, size, **k)


class Posed:
    """Somebody on their bones. Directions are as the viewer would see them from in front (x to the viewer's right, y up, z toward the viewer); stand() turns them afterwards."""

    def __init__(self, file, coll=None, rig=None, names=None):
        before = set(bpy.data.objects)
        with bpy.data.libraries.load(os.path.join(ART, file)) as (a, b):
            if coll:
                b.collections = [coll]
            else:
                b.objects = [n for n in a.objects if n in names]
        for c in (b.collections if coll else []):
            bpy.context.scene.collection.children.link(c)
        self.new = [o for o in bpy.data.objects if o not in before]
        if not coll:
            for o in self.new:
                bpy.context.scene.collection.objects.link(o)
        self.rig = next(o for o in self.new if o.type == "ARMATURE")
        self.skin = [o for o in self.new if o.type == "MESH"]
        for o in self.new:
            o.hide_render = False
        self.rig.parent = None
        self.rig.matrix_world = Matrix.Identity(4)
        for o in self.skin:
            if o.parent != self.rig:
                o.matrix_world = Matrix.Identity(4)
            for m in o.modifiers:
                if m.type == "SUBSURF":
                    m.levels = m.render_levels = 2
        bpy.context.view_layer.update()

    def bone(self, n):
        return self.rig.pose.bones[n]

    def aim(self, bone, d, twist=0.0):
        d = V((d[0], -d[2], d[1])).normalized()
        p = self.bone(bone)
        rest = p.bone.matrix_local.to_3x3()
        a = rest @ V((0, 1, 0))
        up = p.parent
        follow = (up.matrix.to_3x3() @ up.bone.matrix_local.to_3x3().inverted()) if up else Matrix.Identity(3)
        q = (follow @ a).rotation_difference(d).to_matrix()
        p.matrix = Matrix.Translation(p.head) @ (Matrix.Rotation(math.radians(twist), 3, d) @ q @ follow @ rest).to_4x4()
        bpy.context.view_layer.update()

    def turn(self, bone, axis, degrees):
        p = self.bone(bone)
        v = {"x": V((1, 0, 0)), "y": V((0, 0, 1)), "z": V((0, -1, 0))}[axis]
        p.matrix = Matrix.Translation(p.head) @ Matrix.Rotation(math.radians(degrees), 4, v) @ Matrix.Translation(-p.head) @ p.matrix
        bpy.context.view_layer.update()

    def stand(self, m):
        self.rig.matrix_world = m
        bpy.context.view_layer.update()
        return self

    def where(self, bone, tail=True):
        b = self.bone(bone)
        return self.rig.matrix_world @ (b.tail if tail else b.head)


class Kid(Posed):
    """One of Volejboll!'s people. look: 0 looking, 1 blinking, 2 straining, 3 glad, 4 sorry."""

    def __init__(self, name="You", look=0, shirt=None, shorts=None):
        super().__init__("volley/players.blend", coll=name)
        o = self.skin[0]
        for i, m in enumerate(o.data.materials):
            n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
            n.inputs["Roughness"].default_value = 0.62 if "Skin" in m.name or "Face" in m.name else 0.8
            if "Skin" in m.name or "Face" in m.name:
                n.inputs["Subsurface Weight"].default_value = 0.10
                n.inputs["Subsurface Radius"].default_value = (0.05, 0.02, 0.012)
            for q in m.node_tree.nodes:
                if q.type == "TEX_IMAGE":
                    q.image = bpy.data.images.load(os.path.join(ART, "..", "unity/MoveItGames/Assets/Games/Volley/Art/volley_faces.png"), check_existing=True)
            word = m.name.split(" ", 1)[1]
            if shirt and word.startswith("Team"):
                self.dye(m, shirt)
            if shorts and word.startswith("Shorts"):
                self.dye(m, shorts)
            if "Face" in m.name and look:
                L = o.data.uv_layers[0]
                for p in o.data.polygons:
                    if p.material_index == i:
                        for k in p.loop_indices:
                            L.data[k].uv.x += look / 8

    @staticmethod
    def dye(m, c):
        for n in m.node_tree.nodes:
            if n.type == "MIX":
                n.inputs[6].default_value = (*lin(c), 1)
            if n.type == "BSDF_PRINCIPLED" and not n.inputs["Base Color"].is_linked:
                n.inputs["Base Color"].default_value = (*lin(c), 1)

    def arm(self, side, up, fore=None):
        """side: "L" is on the viewer's right when they face us."""
        self.aim("UpperArm." + side, up)
        self.aim("LowerArm." + side, fore or up)
        self.aim("Hand." + side, fore or up)

    def leg(self, side, up, low=None):
        self.aim("UpperLeg." + side, up)
        self.aim("LowerLeg." + side, low or up)


class Dino(Posed):
    def __init__(self, action="Idle", frame=0):
        super().__init__("vrapo/vrapo.blend", coll="Dino")
        with bpy.data.libraries.load(os.path.join(ART, "vrapo/vrapo.blend")) as (a, b):
            b.actions = [action]
        self.rig.animation_data_create()
        self.rig.animation_data.action = b.actions[0]
        if b.actions[0].slots:
            self.rig.animation_data.action_slot = b.actions[0].slots[0]
        bpy.context.scene.frame_set(frame)
        # the pose kept, the action let go: the bones can be moved on
        keep = {p.name: p.matrix_basis.copy() for p in self.rig.pose.bones}
        self.rig.animation_data_clear()
        for p in self.rig.pose.bones:
            p.matrix_basis = keep[p.name]
        for m in bpy.data.materials:
            n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m.node_tree and m.name.startswith("Dino") else None
            if n:
                n.inputs["Roughness"].default_value = 0.25 if "Eye" in m.name else 0.5
        bpy.context.view_layer.update()


# ------------------------------------------------------------------------------------------------ ground, sky, light

def sheet(name, X, Y, Z, C, rough=0.95):
    """A field of corners (numpy grids) with their colours (sRGB)."""
    ny, nx = X.shape
    me = bpy.data.meshes.new(name)
    i = np.arange(nx * ny).reshape(ny, nx)
    F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4)
    me.vertices.add(nx * ny)
    me.vertices.foreach_set("co", np.stack([X, Y, Z], -1).astype(np.float32).ravel())
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", F.ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, 4))
    me.polygons.foreach_set("loop_total", np.full(len(F), 4))
    me.update(calc_edges=True)
    me.polygons.foreach_set("use_smooth", np.ones(len(F), bool))
    c = np.clip(C, 0, 1)
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    me.color_attributes.new("Paint", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.dstack([c, np.ones_like(X)]).astype(np.float32).ravel())
    m = vk.material("Painted", True)
    if rough != 0.6:
        m = m.copy()
        m.name = name + " paint"
        next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = rough
    me.materials.append(m)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def cloudy(x, y, seed=0):
    """Soft noise for whole fields, about -1 .. 1."""
    x, y = np.asarray(x, np.float64), np.asarray(y, np.float64)
    i, j = np.floor(x), np.floor(y)
    f, g = x - i, y - j
    f, g = f * f * f * (f * (f * 6 - 15) + 10), g * g * g * (g * (g * 6 - 15) + 10)

    def h(a, b):
        s = np.sin(a * 127.1 + b * 311.7 + seed * 74.7) * 43758.5453
        return (s - np.floor(s)) * 2 - 1
    return (h(i, j) * (1 - f) + h(i + 1, j) * f) * (1 - g) + (h(i, j + 1) * (1 - f) + h(i + 1, j + 1) * f) * g


def world(stops, strength=1.0):
    """stops: [(how high 0 .. 1, colour)]"""
    w = bpy.data.worlds.new("Sky")
    bpy.context.scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    tc, sep, r = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs[2], r.inputs[0])
    e = r.color_ramp.elements
    while len(e) < len(stops):
        e.new(0.5)
    for q, (t, c) in zip(e, stops):
        q.position, q.color = t, (*lin(c), 1)
    nt.links.new(r.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength


def sun(way, power, colour, soft=2.0):
    d = bpy.data.lights.new("Sun", "SUN")
    d.energy, d.color, d.angle = power, lin(colour), math.radians(soft)
    o = bpy.data.objects.new("Sun", d)
    o.rotation_euler = V(way).to_track_quat("Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)


def lamp(name, a, size, power, colour, to):
    d = bpy.data.lights.new(name, "AREA")
    d.shape, d.size, d.energy, d.color = "DISK", size, power, lin(colour)
    o = bpy.data.objects.new(name, d)
    o.location = a
    o.rotation_euler = (V(to) - V(a)).to_track_quat("-Z", "Y").to_euler()
    o.visible_camera = False
    bpy.context.scene.collection.objects.link(o)
    return o


def haze(colour, near, far, most):
    """The air between: every stuff goes toward `colour` from `near` metres on, `most` of it at `far`."""
    for m in bpy.data.materials:
        if not m.node_tree or m.get("hazed"):
            continue
        nt = m.node_tree
        out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL" and n.inputs[0].is_linked), None)
        if not out:
            continue
        m["hazed"] = True
        src = out.inputs[0].links[0].from_socket
        cam, mr, em, mx = (nt.nodes.new(t) for t in ("ShaderNodeCameraData", "ShaderNodeMapRange", "ShaderNodeEmission", "ShaderNodeMixShader"))
        mr.interpolation_type = "SMOOTHSTEP"
        mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value, mr.inputs["To Max"].default_value = near, far, most
        em.inputs[0].default_value = (*lin(colour), 1)
        nt.links.new(cam.outputs["View Distance"], mr.inputs[0])
        nt.links.new(mr.outputs[0], mx.inputs[0])
        nt.links.new(src, mx.inputs[1])
        nt.links.new(em.outputs[0], mx.inputs[2])
        nt.links.new(mx.outputs[0], out.inputs[0])


def camera(eye, look, fov, w=1920, h=1080, roll=0.0):
    """fov: up and down, as Unity's."""
    s = bpy.context.scene
    c = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    s.collection.objects.link(c)
    q = (V(look) - V(eye)).to_track_quat("-Z", "Y").to_matrix() @ Matrix.Rotation(math.radians(roll), 3, "Z")
    c.matrix_world = Matrix.Translation(eye) @ q.to_4x4()
    c.data.sensor_fit, c.data.sensor_height = "VERTICAL", 24
    c.data.lens = 12 / math.tan(math.radians(fov) / 2)
    c.data.clip_end, c.data.clip_start = 3000, 0.05
    s.camera = c
    s.render.resolution_x, s.render.resolution_y = w, h
    return c


def seen(p):
    """Where a place is in the picture (0 .. 1 from the upper left)."""
    from bpy_extras.object_utils import world_to_camera_view
    bpy.context.view_layer.update()
    q = world_to_camera_view(bpy.context.scene, bpy.context.scene.camera, V(p))
    return round(q.x, 4), round(1 - q.y, 4)


def shoot(path, samples=64, part=1.0, exposure=0.0, bounces=5, look="None", view="Standard"):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
            for d in prefs.devices:
                d.use = d.type == kind
            s.cycles.device = "GPU"
            break
        except TypeError:
            continue
    s.cycles.samples, s.cycles.use_denoising, s.cycles.max_bounces, s.cycles.sample_clamp_indirect = samples, True, bounces, 5
    s.view_settings.view_transform, s.view_settings.look, s.view_settings.exposure = view, look, exposure
    s.render.resolution_percentage = int(100 * part)
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("SHOT", path, "TRIS", sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH"))


def options():
    a = sys.argv[sys.argv.index("--") + 1:]
    g = lambda n, d: type(d)(a[a.index(n) + 1]) if n in a else d
    return a, g


# ------------------------------------------------------------------------------------------------ plain made things (Unity's axes, looking at the viewer)

def tone(c, much=0.16, y0=0.0, y1=1.0):
    """A colour with a little depth: cooler and darker below, lighter on top."""
    lo, hi = mix(c, "#4A2F6B", much), mix(c, "#FFFFFF", much * 0.8)
    return lambda q, n, i, j: mix(lo, hi, ease((q.y - y0) / max(1e-6, y1 - y0)) * 0.75 + 0.25 * (0.5 + 0.5 * n.y))


def lathe(p, prof, mat="Painted", at=(0, 0, 0), n=32, paint=None, squash=1.0):
    """prof: [(radius, height)] from below."""
    rows = [[(at[0] + math.cos(TAU * j / n) * r, at[1] + y, at[2] + math.sin(TAU * j / n) * r * squash) for j in range(n)] if r > 1e-4 else [(at[0], at[1] + y, at[2])] for r, y in prof]
    return p.rows(rows, mat, paint=paint)


def rounded(p, a, size, r=0.03, mat="Painted", paint=None, turn=0.0, lean=0.0, tilt=0.0, seg=3):
    """A box with round edges."""
    m = Matrix.Rotation(math.radians(turn), 3, "Y") @ Matrix.Rotation(math.radians(tilt), 3, "X") @ Matrix.Rotation(math.radians(lean), 3, "Z")
    x, y, z = (v / 2 for v in size)
    r = min(r, x * 0.98, y * 0.98, z * 0.98)

    def ring(h, inset):
        out = []
        for cx, cz, a0 in ((x - r, z - r, 0), (-x + r, z - r, 90), (-x + r, -z + r, 180), (x - r, -z + r, 270)):
            for k in range(seg + 1):
                t = math.radians(a0 + 90 * k / seg)
                out.append(tuple(V(a) + m @ V((cx + math.cos(t) * (r - inset), h, cz + math.sin(t) * (r - inset)))))
        return out
    rows = []
    for k in range(seg + 1):
        t = math.pi / 2 * k / seg
        rows.append(ring(-y + r - math.sin(math.pi / 2 - t) * r, r - math.cos(math.pi / 2 - t) * r * 0.999))
    for k in range(seg + 1):
        t = math.pi / 2 * k / seg
        rows.append(ring(y - r + math.sin(t) * r, r - math.cos(t) * r * 0.999))
    return p.rows(rows, mat, paint=paint)


def balloon(colour, size=0.30, name="Balloon"):
    """A toy balloon, its knot at the origin."""
    p = Cage(name + colour)
    prof = [(0.0001, 0.0), (0.040, -0.012), (0.030, 0.020), (0.022, 0.040)]
    lathe(p, prof[1:] + [(0.12, 0.12), (0.40, 0.40), (0.72, 0.78), (0.93, 1.20), (1.0, 1.56), (0.94, 1.92), (0.72, 2.22), (0.38, 2.40), (0.0, 2.46)], n=22,
          paint=lambda q, n, i, j: mix(mix(colour, "#5A1F5E", 0.24), mix(colour, "#FFFFFF", 0.16), ease(0.25 + 0.55 * q.y / 2.4 + 0.25 * n.y)))
    o = p.finish(1)
    for s in o.data.materials:
        s2 = s.copy()
        n = next(q for q in s2.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
        n.inputs["Roughness"].default_value, n.inputs["Coat Weight"].default_value, n.inputs["Coat Roughness"].default_value = 0.30, 0.6, 0.08
        n.inputs["Subsurface Weight"].default_value, n.inputs["Subsurface Radius"].default_value = 0.35, (0.5, 0.4, 0.4)
        n.inputs["Subsurface Scale"].default_value = 0.12
        o.data.materials[0] = s2
    o.scale = (size / 2,) * 3
    return o
