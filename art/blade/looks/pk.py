"""Tools for Dueli!'s places (Blender 5.1, headless): closed pieces with softened edges, painted stuffs (a colour that wanders a little, as
gouache does), daylight, the game's own people posed as the game poses them. Metres; x to the right, y away from the viewer, z up."""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
PEOPLE = os.path.join(HERE, "..", "people.blend")
FACES = os.path.join(HERE, "..", "..", "..", "unity", "MoveItGames", "Assets", "Games", "Blade", "Art", "blade_faces.png")
TAU = math.tau
MATS = {}


def srgb(h):
    if isinstance(h, tuple):
        return h
    h = h.lstrip("#")
    v = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92 for c in v)


def lerp(a, b, t):
    return a + (b - a) * t


def clamp(x, a=0.0, b=1.0):
    return max(a, min(b, x))


def ease(a, b, x):
    t = clamp((x - a) / (b - a))
    return t * t * (3 - 2 * t)


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()


# ---------------------------------------------------------------------------------------------- stuffs

def mat(name, colour, rough=0.7, spec=0.3, wander=0.10, size=1.6, second=None, metal=0.0, coat=0.0, glow=0.0, sheen=0.0, through=0.0, bump=0.0, bump_size=0.05):
    """A painted stuff: its colour goes lighter and darker (and toward `second`) in soft patches of about `size` metres."""
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    MATS[name] = m
    m.use_nodes = True
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    c = srgb(colour)
    p.inputs["Base Color"].default_value = (*c, 1)
    p.inputs["Roughness"].default_value = rough
    p.inputs["Specular IOR Level"].default_value = spec
    p.inputs["Metallic"].default_value = metal
    p.inputs["Coat Weight"].default_value = coat
    p.inputs["Coat Roughness"].default_value = 0.15
    p.inputs["Sheen Weight"].default_value = sheen
    if glow:
        p.inputs["Emission Color"].default_value = (*c, 1)
        p.inputs["Emission Strength"].default_value = glow
    if through:
        p.inputs["Transmission Weight"].default_value = 0
        p.inputs["Subsurface Weight"].default_value = through
        p.inputs["Subsurface Radius"].default_value = (0.3, 0.25, 0.15)
    if wander or second:
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        n = nt.nodes.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = 1 / size
        n.inputs["Detail"].default_value = 3
        nt.links.new(geo.outputs["Position"], n.inputs["Vector"])
        r = nt.nodes.new("ShaderNodeValToRGB")
        r.color_ramp.elements[0].position, r.color_ramp.elements[1].position = 0.30, 0.70
        a = tuple(clamp(v * (1 - wander * 1.6)) for v in c)
        b = srgb(second) if second else tuple(clamp(v * (1 + wander * 1.3)) for v in c)
        r.color_ramp.elements[0].color, r.color_ramp.elements[1].color = (*a, 1), (*b, 1)
        nt.links.new(n.outputs[0], r.inputs[0])
        nt.links.new(r.outputs[0], p.inputs["Base Color"])
    if bump:
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        n = nt.nodes.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = 1 / bump_size
        n.inputs["Detail"].default_value = 4
        nt.links.new(geo.outputs["Position"], n.inputs["Vector"])
        b = nt.nodes.new("ShaderNodeBump")
        b.inputs["Strength"].default_value = bump
        b.inputs["Distance"].default_value = bump_size * 0.3
        nt.links.new(n.outputs[0], b.inputs["Height"])
        nt.links.new(b.outputs[0], p.inputs["Normal"])
    return m


def boards(name, one, two, gap, long=2.4, wide=0.2, turn=90, rough=0.45, spec=0.35, plane="xy", grain=0.10, gap_size=0.006):
    """Boards or stones laid in rows by where they are in the world: every one its own tone."""
    if name in MATS:
        return MATS[name]
    m = mat(name, one, rough, spec, wander=0)
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    geo, mp = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeMapping")
    if plane == "xz":
        mp.inputs["Rotation"].default_value = (math.radians(-90), 0, 0)
    elif plane == "yz":
        mp.inputs["Rotation"].default_value = (math.radians(-90), 0, math.radians(-90))
    else:
        mp.inputs["Rotation"].default_value = (0, 0, math.radians(turn))
    nt.links.new(geo.outputs["Position"], mp.inputs[0])
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Color1"].default_value, br.inputs["Color2"].default_value = (*srgb(one), 1), (*srgb(two), 1)
    br.inputs["Mortar"].default_value = (*srgb(gap), 1)
    br.inputs["Scale"].default_value, br.inputs["Mortar Size"].default_value = 1.0, gap_size
    br.inputs["Mortar Smooth"].default_value = 0.3
    br.inputs["Brick Width"].default_value, br.inputs["Row Height"].default_value = long, wide
    br.offset = 0.37
    nt.links.new(mp.outputs[0], br.inputs["Vector"])
    # the grain: long soft streaks
    s = nt.nodes.new("ShaderNodeMapping")
    s.inputs["Scale"].default_value = (1.2, 16, 16)
    nt.links.new(mp.outputs[0], s.inputs[0])
    n = nt.nodes.new("ShaderNodeTexNoise")
    n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = 1.5, 3
    nt.links.new(s.outputs[0], n.inputs["Vector"])
    hs = nt.nodes.new("ShaderNodeHueSaturation")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["To Min"].default_value, mr.inputs["To Max"].default_value = 1 - grain * 1.6, 1 + grain
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = 0.3, 0.7
    nt.links.new(n.outputs[0], mr.inputs[0])
    nt.links.new(mr.outputs[0], hs.inputs["Value"])
    nt.links.new(br.outputs["Color"], hs.inputs["Color"])
    nt.links.new(hs.outputs[0], p.inputs["Base Color"])
    return m


# ---------------------------------------------------------------------------------------------- pieces

class Piece:
    """Any number of closed surfaces in one object."""

    def __init__(self, name):
        self.name, self.v, self.f, self.m, self.mats = name, [], [], [], []

    def slot(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def quads(self, rows, m, around=False, flip=False):
        base, c = len(self.v), len(rows[0])
        self.v += [Vector(p) for r in rows for p in r]
        s = self.slot(m)
        for j in range(len(rows) - 1):
            for i in range(c if around else c - 1):
                a, b = base + j * c + i, base + j * c + (i + 1) % c
                q = [a, b, b + c, a + c]
                self.f.append(q[::-1] if flip else q)
                self.m.append(s)
        return base

    def cap(self, ring, m, flip=False):
        base = len(self.v)
        self.v += [Vector(p) for p in ring]
        q = list(range(base, base + len(ring)))
        self.f.append(q[::-1] if flip else q)
        self.m.append(self.slot(m))

    def box(self, x0, x1, y0, y1, z0, z1, m, r=0.02, turn=0.0, about=None):
        """A box with rounded edges (r), turned about z (degrees) round its middle."""
        import bmesh
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts:
            v.co = Vector((v.co.x * (x1 - x0), v.co.y * (y1 - y0), v.co.z * (z1 - z0)))
        r = min(r, 0.45 * min(abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)))
        if r > 0.001:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=r, segments=2, profile=0.6, affect="EDGES")
        self._take(bm, Matrix.Translation(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)) @ Matrix.Rotation(math.radians(turn), 4, "Z"), m)

    def _take(self, bm, M, m):
        import bmesh
        bm.normal_update()
        base = len(self.v)
        bm.verts.index_update()
        self.v += [M @ v.co for v in bm.verts]
        s = self.slot(m)
        for f in bm.faces:
            self.f.append([base + v.index for v in f.verts])
            self.m.append(s)
        bm.free()

    def ball(self, at, r, m, sub=3, rough=0.0, seed=0, turn=None, flat=None):
        """A round lump; rough: how far its skin wanders (a share of the radius), flat: nothing under this z."""
        import bmesh
        r = Vector((r, r, r)) if isinstance(r, (int, float)) else Vector(r)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
        T = (turn or Matrix.Identity(3))
        for v in bm.verts:
            d = v.co.copy()
            k = 1 + rough * (noise.noise(d * 1.6 + Vector((seed * 7.3, seed * 1.9, 0))) * 1.5 + 0.5 * noise.noise(d * 3.4 + Vector((seed, 0, seed * 3.1))))
            v.co = T @ Vector((d.x * r.x, d.y * r.y, d.z * r.z)) * k + Vector(at)
            if flat is not None:
                v.co.z = max(flat, v.co.z)
        self._take(bm, Matrix.Identity(4), m)

    def tube(self, path, radius, m, around=12, caps=True, closed=False, up=None, squash=1.0):
        path = [Vector(p) for p in path]
        n = len(path)
        rad = radius if callable(radius) else (lambda t: radius[min(n - 1, int(round(t * (n - 1))))]) if isinstance(radius, (list, tuple)) else (lambda t: radius)
        prev, rows = None, []
        for i, p in enumerate(path):
            a, b = path[(i - 1) % n if closed else max(0, i - 1)], path[(i + 1) % n if closed else min(n - 1, i + 1)]
            d = (b - a).normalized()
            ref = Vector(up) if up else (prev if prev is not None else (Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((0, -1, 0))))
            side = d.cross(ref).normalized()
            nrm = side.cross(d).normalized()
            prev = nrm
            r = rad(i / max(1, n - 1))
            rows.append([p + side * (math.cos(TAU * k / around) * r) + nrm * (math.sin(TAU * k / around) * r * squash) for k in range(around)])
        if closed:
            rows.append(rows[0])
        self.quads(rows, m, around=True)
        if caps and not closed:
            self.cap(rows[0], m, flip=True)
            self.cap(rows[-1], m)

    def turned(self, profile, m, at=(0, 0, 0), n=48, axis=None):
        """A round thing from its outline [(radius, z) ...], the bottom first."""
        at = Vector(at)
        T = axis or Matrix.Identity(3)
        rows = [[at + T @ Vector((math.cos(TAU * k / n) * r, math.sin(TAU * k / n) * r, z)) for k in range(n)] for r, z in profile]
        self.quads(rows, m, around=True)
        if profile[0][0] > 1e-4:
            self.cap(rows[0], m, flip=True)
        if profile[-1][0] > 1e-4:
            self.cap(rows[-1], m)

    def slab(self, outline, y0, y1, m, r=0.0):
        """A flat shape (x, z going round) with a thickness from y0 to y1."""
        a = [Vector((p[0], y0, p[1])) for p in outline]
        b = [Vector((p[0], y1, p[1])) for p in outline]
        area = sum(outline[i][0] * outline[(i + 1) % len(outline)][1] - outline[(i + 1) % len(outline)][0] * outline[i][1] for i in range(len(outline)))
        fl = area < 0
        self.cap(a, m, flip=fl)
        self.cap(b, m, flip=not fl)
        self.quads([a, b], m, around=True, flip=not fl)

    def finish(self, sharp=35, smooth=True, parent=None):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        for m in self.mats:
            me.materials.append(m)
        me.polygons.foreach_set("material_index", self.m)
        me.polygons.foreach_set("use_smooth", [smooth] * len(self.f))
        me.update()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        if smooth and sharp:
            with bpy.context.temp_override(object=ob, selected_editable_objects=[ob], active_object=ob):
                bpy.ops.object.shade_smooth_by_angle(angle=math.radians(sharp))
        return ob


# ---------------------------------------------------------------------------------------------- light, camera, picture

def world(low, high, strength, sun_side=None):
    """The sky's own light and what shows where nothing stands: from `low` at the horizon to `high` overhead."""
    w = bpy.data.worlds.new("Sky")
    bpy.context.scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    tc, sep, ramp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs[2], ramp.inputs[0])
    e = ramp.color_ramp.elements
    e[0].position, e[0].color = 0.0, (*srgb(low), 1)
    e[1].position, e[1].color = 0.55, (*srgb(high), 1)
    nt.links.new(ramp.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength
    return nt, bg, ramp


def sun(way, power, colour, soft=2.5):
    """way: toward it."""
    L = bpy.data.lights.new("Sun", "SUN")
    L.energy, L.color, L.angle = power, srgb(colour), math.radians(soft)
    o = bpy.data.objects.new("Sun", L)
    o.rotation_euler = Vector(way).to_track_quat("Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)


def area(name, at, size, power, colour, to, wide=None):
    L = bpy.data.lights.new(name, "AREA")
    L.shape, L.size, L.energy, L.color = ("RECTANGLE" if wide else "DISK"), size, power, srgb(colour)
    if wide:
        L.size_y = wide
    o = bpy.data.objects.new(name, L)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    o.visible_camera = False
    bpy.context.scene.collection.objects.link(o)
    return o


def camera(eye, look, fov, w=1920, h=1080):
    """fov: up and down, as Unity's."""
    s = bpy.context.scene
    c = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    s.collection.objects.link(c)
    c.location = eye
    c.rotation_euler = (Vector(look) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    c.data.sensor_fit, c.data.sensor_height = "VERTICAL", 24
    c.data.lens = 12 / math.tan(math.radians(fov) / 2)
    c.data.clip_end = 2000
    s.camera = c
    s.render.resolution_x, s.render.resolution_y = w, h
    return c


def shoot(path, samples=96, part=1.0, look="None", exposure=0.0, gamma=1.0, bounces=6, view="Standard"):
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
    s.cycles.samples, s.cycles.use_denoising, s.cycles.max_bounces = samples, True, bounces
    s.cycles.sample_clamp_indirect = 6
    s.view_settings.view_transform = view
    s.view_settings.look = look
    s.view_settings.exposure, s.view_settings.gamma = exposure, gamma
    s.render.resolution_percentage = int(100 * part)
    s.render.filepath = path
    s.render.film_transparent = False
    bpy.ops.render.render(write_still=True)
    print("SHOT", path)


# ---------------------------------------------------------------------------------------------- the game's people

HIPS, SHOULDER_UP, SHOULDER_OUT, UPPER, FORE, HEAD_UP, LEG_OUT, LEG_DOWN, THIGH, SHIN, ANKLE = 0.58, 0.305, 0.118, 0.19, 0.19, 0.60, 0.076, 0.10, 0.20, 0.20, 0.075


def quat(x=0, y=0, z=0):
    """Unity's Euler turn (z, then x, then y) in the figure's own left-handed axes, as a plain matrix."""
    x, y, z = (math.radians(q) for q in (x, y, z))
    X = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]])
    Y = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
    Z = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]])
    return Y @ X @ Z


def unit(v):
    return v / (np.linalg.norm(v) + 1e-9)


def hanging(d, front):
    y = -unit(d)
    z = front - y * np.dot(front, y)
    z = unit(z) if np.linalg.norm(z) > 1e-3 else unit(np.cross(y, [1, 0, 0]))
    return np.stack([np.cross(y, z), y, z], 1)


def looking(z, up):
    z = unit(z)
    y = unit(up - z * np.dot(up, z))
    return np.stack([np.cross(y, z), y, z], 1)


def joints(torso=(4, 0, 0), head=(0, 0, 0), hand_r=(0.2, 0.8, 0.25), hand_l=(-0.2, 0.7, 0.15), blade=(0, 0.6, 0.7), edge=(0, -1, 0), crouch=0.04, feet=((-0.12, 0.0), (0.12, 0.0)), feet_yaw=(-12, 12), lift=(0, 0), left=False):
    """Every bone's turn and place in the figure's own axes (x its right, y up, z ahead): BladeFigure.Set in short."""
    B = {}
    hips = np.array([0, HIPS - crouch, 0.0])
    tx, ty, tz = torso
    B["Hips"] = (quat(tx * 0.25, ty * 0.35, -tz * 0.25), hips)
    T = quat(0, ty, 0) @ quat(tx, 0, -tz)
    B["Chest"] = (T, hips)
    neck = hips + T @ np.array([0, 0.375, 0])
    hx, hy, hz = head
    H = quat(tx * 0.35, ty * 0.35, -tz * 0.35) @ quat(0, hy, 0) @ quat(hx, 0, -hz)
    B["Head"] = (H, neck + H @ np.array([0, HEAD_UP - 0.375, 0]))
    for side, hand in ((-1, hand_l), (1, hand_r)):
        s = hips + T @ np.array([side * SHOULDER_OUT, SHOULDER_UP, 0])
        line = np.array(hand, float) - s
        far = min(max(np.linalg.norm(line), 0.09), 0.62)
        line = unit(line)
        to = s + line * far
        stretch = max(1.0, far / (UPPER + FORE - 0.008))
        a, f = UPPER * stretch, FORE * stretch
        along = (a * a - f * f + far * far) / (2 * far)
        p = np.array([side * 0.75, -1, -0.35])
        pole = unit(p - line * np.dot(p, line))
        elbow = s + line * along + pole * math.sqrt(max(0, a * a - along * along))
        S = np.diag([1, stretch, 1])
        k = ".L" if side < 0 else ".R"
        B["UpperArm" + k] = (hanging(elbow - s, pole) @ S, s)
        B["LowerArm" + k] = (hanging(to - elbow, pole) @ S, elbow)
        up = unit(elbow - to)
        if (side < 0) == left:
            z = unit(np.array(blade, float))
            e = np.array(edge, float)
            e = e - z * np.dot(e, z)
            if np.linalg.norm(e) < 1e-2:
                e = np.array([0, 1, 0]) - z * z[1]
            B["Sword"] = (looking(z, e), to)
        else:
            z = np.array([-side * 0.2, 0.1, 1.0])
        z = z - up * np.dot(z, up)
        if np.linalg.norm(z) < 1e-2:
            z = np.cross(up, [1, 0, 0])
        B["Hand" + k] = (looking(z, up), to)
    for i, side in enumerate((-1, 1)):
        k = ".L" if side < 0 else ".R"
        j = hips + np.array([side * LEG_OUT, -LEG_DOWN, 0])
        foot = np.array([feet[i][0], ANKLE + lift[i], feet[i][1]])
        line = foot - j
        far = min(np.linalg.norm(line), 0.62)
        line = unit(line)
        foot = j + line * far
        stretch = max(1.0, far / (THIGH + SHIN - 0.004))
        a, f = THIGH * stretch, SHIN * stretch
        along = (a * a - f * f + far * far) / (2 * far)
        yaw = quat(0, feet_yaw[i], 0)
        p = yaw @ np.array([0, 0, 1.0])
        pole = unit(p - line * np.dot(p, line))
        knee = j + line * along + pole * math.sqrt(max(0, a * a - along * along))
        S = np.diag([1, stretch, 1])
        B["UpperLeg" + k] = (hanging(knee - j, pole) @ S, j)
        B["LowerLeg" + k] = (hanging(foot - knee, pole) @ S, knee)
        B["Foot" + k] = (yaw, foot)
    return B


# where each bone's own frame sits when the model stands with its arms out (BladeRig's rest)
def rests():
    R = {"Hips": (np.eye(3), np.array([0, HIPS, 0])), "Chest": (np.eye(3), np.array([0, HIPS, 0])), "Head": (np.eye(3), np.array([0, HIPS + HEAD_UP, 0]))}
    for side, k in ((-1, ".L"), (1, ".R")):
        s = np.array([side * SHOULDER_OUT, HIPS + SHOULDER_UP, 0])
        d = np.array([side * 1.0, 0, 0])
        pole = np.array([0, -1.0, 0])
        R["UpperArm" + k] = (hanging(d, pole), s)
        R["LowerArm" + k] = (hanging(d, pole), s + d * UPPER)
        R["Hand" + k] = (looking(np.array([0, 0, 1.0]), -d), s + d * (UPPER + FORE))
        j = np.array([side * LEG_OUT, HIPS - LEG_DOWN, 0])
        R["UpperLeg" + k] = (np.eye(3), j)
        R["LowerLeg" + k] = (np.eye(3), j - np.array([0, THIGH, 0]))
        R["Foot" + k] = (np.eye(3), j - np.array([0, THIGH + SHIN, 0]))
    return R


_STUFF = dict(Skin=(0.50, 0.35, 0.10), Hair=(0.55, 0.30, 0.0), Shoes=(0.35, 0.45, 0.0), Sole=(0.6, 0.3, 0.0))


def person(name, at, yaw, pose, face=0, sword="Sword", team=None, glass=False, hide=()):
    """One of people.blend's, standing at `at`, looking `yaw` degrees round from straight ahead (away from the viewer)."""
    if name not in bpy.data.collections:
        with bpy.data.libraries.load(PEOPLE) as (src, dst):
            dst.collections = [c for c in (name, "Sword") if c not in bpy.data.collections]
    B, R = joints(**pose), rests()
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))

    def out(p):
        """The figure's own axes to the scene's."""
        x, y, z = p[:, 0], p[:, 1], p[:, 2]
        return np.stack([at[0] + x * c + z * s, at[1] - x * s + z * c, at[2] + y], 1)
    src = next(o for o in bpy.data.collections[name].objects if o.type == "MESH")
    me = src.data.copy()
    P = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", P)
    P = P.reshape(-1, 3)
    P = np.stack([-P[:, 0], P[:, 2], -P[:, 1]], 1)
    Q, total = np.zeros_like(P), np.zeros(len(P))
    names = [g.name for g in src.vertex_groups]
    W = {n: np.zeros(len(P)) for n in names}
    for v in me.vertices:
        for g in v.groups:
            W[names[g.group]][v.index] = g.weight
    for n, w in W.items():
        if n not in B or not w.any():
            continue
        (A, a), (C, r) = B[n], R[n]
        M = A @ C.T
        Q += w[:, None] * ((P - r) @ M.T + a)
        total += w
    Q /= np.maximum(total, 1e-6)[:, None]
    me.vertices.foreach_set("co", out(Q).ravel())
    me.update()
    ob = bpy.data.objects.new(name + " posed", me)
    bpy.context.scene.collection.objects.link(ob)
    # (their look: a column of the faces' picture)
    for i, m in enumerate(me.materials):
        if m is None:
            continue
        p = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
        kind = m.name.split()[-1].split(".")[0]
        r, sp, coat = _STUFF.get(kind, (0.85, 0.2, 0.0))
        p.inputs["Roughness"].default_value, p.inputs["Specular IOR Level"].default_value = r, sp
        if kind == "Skin" or kind == "Face":
            p.inputs["Subsurface Weight"].default_value = 0.12
            p.inputs["Subsurface Radius"].default_value = (0.08, 0.03, 0.02)
        for q in m.node_tree.nodes:
            if q.type == "TEX_IMAGE":
                q.image = bpy.data.images.load(FACES, check_existing=True)
        if kind == "Face" and face:
            L = me.uv_layers["UVMap"]
            for poly in me.polygons:
                if poly.material_index == i:
                    for li in poly.loop_indices:
                        L.data[li].uv.x += 0.25 * face
    if sword:
        s0 = next(o for o in bpy.data.collections["Sword"].objects if o.type == "MESH")
        me = s0.data.copy()
        P = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", P)
        P = P.reshape(-1, 3)
        P = np.stack([-P[:, 0], P[:, 2], -P[:, 1]], 1)
        A, a = B["Sword"]
        me.vertices.foreach_set("co", out(P @ A.T + a).ravel())
        me.update()
        so = bpy.data.objects.new(name + " sword", me)
        bpy.context.scene.collection.objects.link(so)
        for i, m in enumerate(me.materials):
            if m and "Team" in m.name and team:
                k = m.copy()
                q = next(q for q in k.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
                q.inputs["Base Color"].default_value = (*srgb(team), 1)
                q.inputs["Roughness"].default_value = 0.35
                me.materials[i] = k
        return ob, so
    return ob, None
