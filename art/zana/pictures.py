"""Zana's pictures for a cover, a shop, a poster (run.sh --pictures [names] [--samples n] [--percent 50]): posed from zana.blend and folk.blend, which it only reads, in the wood of garden.py.

    poster    the cover: she draws a sign in the air before the moon, the kids under her, the wood's mischief on both sides (16:9)          square    the same, square
    hero      she with her wand, on nothing          poses    six poses on nothing, one file each          foes    the imps, the flower, the trolls on nothing          family    with Dino, Vishu!'s doll and Pikturo!'s brush
    -> brand/zana/*.png; the light over the first two and the name: tools/zana/poster.py
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import garden  # noqa: E402
import look  # noqa: E402
import vk  # noqa: E402
import wand  # noqa: E402
from poses import Zana, to  # noqa: E402
from shapes import SIGNS, hexa  # noqa: E402

OUT = os.path.abspath(os.path.join(HERE, "..", "..", "brand", "zana"))
ACCENT = {"dash": "#FFB43C", "bar": "#3FD0E0", "vee": "#FF7FB4", "roof": "#8A5CF0", "ring": "#7BE0A0", "bolt": "#B8F05A"}


# ------------------------------------------------------------------------------------------------ who's in them

def her():
    with bpy.data.libraries.load(os.path.join(HERE, "zana.blend")) as (there, here):
        here.objects = [n for n in there.objects if n not in ("Camera", "Key", "Fill", "Rim")]
    for o in here.objects:
        bpy.context.scene.collection.objects.link(o)
    z = Zana()
    z.reset()
    return z


class Folk:
    """Somebody out of folk.blend on their bones."""

    def __init__(self, name, at, turn=0.0, size=1.0, lean=0.0, nod=0.0, sign=None):
        with bpy.data.libraries.load(os.path.join(HERE, "folk.blend")) as (there, here):
            here.objects = [n for n in there.objects if n in (name, name + " bones")]
        for o in here.objects:
            bpy.context.scene.collection.objects.link(o)
            o.hide_render = False
            o.hide_set(False)
        self.rig = next(o for o in here.objects if o.type == "ARMATURE")
        self.skin = next(o for o in here.objects if o.type == "MESH")
        for m in self.skin.modifiers:
            if m.type == "SUBSURF":
                m.levels = m.render_levels = 2
        self.rig.parent = None
        # at: right, up, away from us; turn: + to the viewer's right
        self.rig.matrix_world = Matrix.Translation((at[0], at[2], at[1])) @ Matrix.Rotation(math.radians(lean), 4, "Y") @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(nod), 4, "X") @ Matrix.Scale(size, 4)
        if self.skin.parent != self.rig:
            self.skin.matrix_world = self.rig.matrix_world
        self.turn_, self.size = turn, size
        if sign:
            self.colour(SIGNS[sign] if isinstance(sign, str) else sign[0], ACCENT[sign] if isinstance(sign, str) else sign[1])
        bpy.context.view_layer.update()

    def colour(self, hide, accent):
        """The small ones wear their sign's colour, as in the game."""
        for s in self.skin.material_slots:
            words = s.material.name.split(".")[0].split()          # (one appended again is "Folk Hide.001")
            c = vk.mix(hide, "#FFFFFF", 0.12) if "Hide" in words else accent if "Accent" in words else None
            if c is None:
                continue
            m = s.material.copy()
            s.link, s.material = "OBJECT", m
            c = [vk.lin(v) for v in (vk.rgb(c) if isinstance(c, str) else c)]
            for n in m.node_tree.nodes:
                if n.type == "MIX":
                    for q in n.inputs:
                        if q.type == "RGBA" and not q.is_linked:
                            q.default_value = (*c, 1)
                if n.type == "BSDF_PRINCIPLED" and not n.inputs["Base Color"].is_linked:
                    n.inputs["Base Color"].default_value = (*c, 1)

    def bend(self, bone, axis, degrees):
        """Round one of its own axes: "x" across, "y" up, "z" out of its face."""
        p = self.rig.pose.bones[bone]
        m = p.bone.matrix_local.to_3x3()
        r = Matrix.Rotation(math.radians(degrees), 3, {"x": Vector((1, 0, 0)), "y": Vector((0, 0, 1)), "z": Vector((0, -1, 0))}[axis])
        p.rotation_mode = "QUATERNION"
        p.rotation_quaternion = (m.inverted() @ r @ m).to_quaternion() @ p.rotation_quaternion
        bpy.context.view_layer.update()
        return self

    def rune(self, sign, bone="Rune", size=0.155, out=0.02, along=0.0):
        with bpy.data.libraries.load(os.path.join(HERE, "folk.blend")) as (there, here):
            here.objects = ["Rune " + sign] if "Rune " + sign in there.objects else ["Rune_" + sign]
        o = here.objects[0]
        bpy.context.scene.collection.objects.link(o)
        o.hide_render = False
        for m in o.modifiers:
            if m.type == "SUBSURF":
                m.levels = m.render_levels = 2
        p = self.rig.pose.bones[bone]
        a = self.rig.matrix_world @ (p.head + (p.tail - p.head).normalized() * along)
        yaw = Matrix.Rotation(math.radians(self.turn_ * 0.4), 4, "Z")
        o.matrix_world = Matrix.Translation(a + yaw @ Vector((0, -out * self.size, 0))) @ yaw @ Matrix.Scale(size * self.size, 4)
        for m in o.data.materials:
            if "Glint" in m.name:
                n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
                n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = n.inputs["Base Color"].default_value[:], 0.45
        return self


def imp(at, turn, sign, wave=0, **k):
    f = Folk("Imp", at, turn, sign=sign, **k)
    f.bend("Arm.L", "z", 34 + 74 * (wave < 0)).bend("Arm.R", "z", -34 - 74 * (wave > 0)).bend("Head", "z", 5 * wave)
    return f.rune(sign)


def the_wand(z, d, size=1.0, along=0.10, L=".R", light=True, lit=5):
    """The wand in her fist, pointing along d."""
    r = 0.115 * size
    st, ck = wand.handle(r), wand.star("Wand star", r, lit)
    wand.shine()
    for m in bpy.data.materials:                              # (the light over the picture is the poster's)
        if m.name.startswith("Wand") and m.node_tree:
            n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None)
            if n:
                n.inputs["Emission Strength"].default_value *= 0.45
    for o in (st, ck):
        for m in o.modifiers:
            m.levels = m.render_levels = 2
    h = z.world("Hand" + L, False).lerp(z.world("Hand" + L), 0.55)
    # (its face to us)
    y = d.normalized()
    f = Vector((0, -1, 0))
    f = (f - y * f.dot(y)).normalized()
    turn = Matrix((y.cross(f), -f, y)).transposed()
    m = Matrix.Translation(h + d.normalized() * (along + r * 1.6)) @ turn.to_4x4()
    st.matrix_world = ck.matrix_world = m
    if light:
        q = bpy.data.lights.new("Wand light", "POINT")
        q.energy, q.color, q.shadow_soft_size = 5.0, (1.0, 0.82, 0.45), 0.06
        o = bpy.data.objects.new("Wand light", q)
        o.location = m.translation + Vector((0, -0.16, 0))
        bpy.context.scene.collection.objects.link(o)
    return m.translation


# ------------------------------------------------------------------------------------------------ her poses

def hang(z, wind=0.0, lift=0.0):
    """Hair, skirt, ribbons in the wind (+ to the viewer's right), lifted when she sinks or turns."""
    for i, b in enumerate(("TailA", "TailB", "TailC", "TailD")):
        z.turn(b, "z", -wind * (0.45 + 0.28 * i) - lift * 0.35)
    for L, k in ((".L", 1), (".R", -1)):
        z.turn("LockA" + L, "z", -wind * 0.6 - k * lift * 0.3); z.turn("LockB" + L, "z", -wind * 0.7)
        z.turn("RibbonA" + L, "z", -wind * 1.2 - k * lift * 0.5); z.turn("RibbonB" + L, "z", -wind * 1.0 - k * 10)
        z.turn("Skirt" + L, "z", -wind * 0.4 - k * lift * 0.9)
    z.turn("Skirt.F", "x", -lift * 0.7); z.turn("Skirt.B", "x", lift * 0.7)


def open_wings(z, back=10, up=0):
    for L, k in ((".L", 1), (".R", -1)):
        z.turn("Wing" + L, "y", -k * back); z.turn("Winglet" + L, "y", -k * back * 0.8)
        z.turn("Wing" + L, "z", k * up)


def draws(z, at=(0, 0, 0), turn=-10, size=1.0):
    """The cover's pose: she sweeps the wand high to the viewer's left, the other arm behind her for balance, one knee drawn up."""
    z.stand(at, turn=turn, lean=7, size=size)
    z.turn("Spine", "z", 6); z.turn("Spine", "y", -10); z.turn("Head", "z", 7); z.turn("Head", "y", 8); z.turn("Head", "x", -3)
    z.aim("Arm.R", to(-0.92, 0.30, 0.24)); z.aim("Fore.R", to(-0.78, 0.60, 0.20)); z.aim("Hand.R", to(-0.72, 0.66, 0.18))
    z.aim("Arm.L", to(0.84, -0.40, 0.05)); z.aim("Fore.L", to(0.92, 0.10, 0.25)); z.aim("Hand.L", to(0.90, 0.40, 0.10))
    z.aim("Leg.R", to(-0.10, -0.86, 0.50)); z.aim("Shin.R", to(0.10, -0.60, -0.78)); z.aim("Leg.L", to(0.16, -0.98, 0.02)); z.aim("Shin.L", to(0.22, -0.96, -0.16))
    z.aim("Foot.R", to(0.05, -0.85, -0.40)); z.aim("Foot.L", to(0.22, -0.92, 0.12))
    hang(z, 15, 12)
    open_wings(z, 6)
    z.face("open,grin,calm")


def hovers(z, turn=0, up=0.06):
    z.stand((0, 0, up), turn=turn)
    z.aim("Leg.R", to(-0.10, -0.92, 0.36)); z.aim("Shin.R", to(0.02, -0.80, -0.58)); z.aim("Leg.L", to(0.10, -0.99, 0.0)); z.aim("Shin.L", to(0.14, -0.96, -0.20))
    z.aim("Foot.R", to(0.0, -0.90, -0.25)); z.aim("Foot.L", to(0.14, -0.94, 0.12))
    hang(z, 5, 4)
    open_wings(z, 6)


def waves(z):
    hovers(z, -6)
    z.turn("Head", "z", -6)
    z.aim("Arm.L", to(0.90, 0.10, 0.22)); z.aim("Fore.L", to(0.52, 0.84, 0.18)); z.aim("Hand.L", to(0.60, 0.79, 0.10))
    z.aim("Arm.R", to(-0.74, -0.64, 0.16)); z.aim("Fore.R", to(-0.66, 0.10, 0.70)); z.aim("Hand.R", to(-0.50, 0.40, 0.75))
    z.face("open,grin,calm")
    the_wand(z, to(-0.30, 0.94, 0.16), 1.1)


def casts(z):
    z.stand((0, 0, 0.08), turn=22, lean=-7)
    z.turn("Spine", "y", 10); z.turn("Head", "y", 4); z.turn("Head", "x", -4)
    z.aim("Arm.R", to(0.30, 0.10, 0.95)); z.aim("Fore.R", to(0.72, 0.42, 0.55)); z.aim("Hand.R", to(0.76, 0.46, 0.46))
    z.aim("Arm.L", to(0.78, -0.40, -0.40)); z.aim("Fore.L", to(0.90, 0.10, -0.40)); z.aim("Hand.L", to(0.88, 0.36, -0.30))
    z.aim("Leg.R", to(-0.42, -0.88, 0.20)); z.aim("Shin.R", to(-0.60, -0.76, -0.24)); z.aim("Leg.L", to(0.34, -0.82, 0.46)); z.aim("Shin.L", to(0.0, -0.90, -0.42))
    z.aim("Foot.R", to(-0.66, -0.74, -0.1)); z.aim("Foot.L", to(0.10, -0.96, -0.1))
    hang(z, -16, 10)
    open_wings(z, 4)
    z.face("open,brave,brave")
    the_wand(z, to(0.76, 0.56, 0.32), 1.1)


def cheers(z):
    z.stand((0, 0, 0.12), turn=5, lean=3)
    z.turn("Head", "z", 7); z.turn("Head", "x", -5)
    for L, k in ((".R", -1), (".L", 1)):
        z.aim("Arm" + L, to(0.80 * k, 0.56, 0.10)); z.aim("Fore" + L, to(0.50 * k, 0.86, 0.10)); z.aim("Hand" + L, to(0.42 * k, 0.90, 0.10))
        z.aim("Leg" + L, to(0.22 * k, -0.90, 0.34)); z.aim("Shin" + L, to(0.12 * k, -0.62, -0.76)); z.aim("Foot" + L, to(0.16 * k, -0.86, -0.42))
    hang(z, 6, 20)
    open_wings(z, 2, 4)
    z.face("happy,grin,calm")


def proud(z):
    hovers(z, -10)
    z.turn("Head", "y", 12); z.turn("Head", "x", -5)
    for L, k in ((".R", -1), (".L", 1)):
        z.aim("Arm" + L, to(0.82 * k, -0.56, -0.12)); z.aim("Fore" + L, to(-0.72 * k, -0.60, 0.34)); z.aim("Hand" + L, to(-0.72 * k, -0.46, 0.40))
    z.face("open,smile,brave")


def afraid(z):
    hovers(z, 5)
    z.turn("Head", "z", 6)
    z.aim("Arm.R", to(-0.46, -0.66, 0.60)); z.aim("Fore.R", to(0.40, 0.84, 0.36)); z.aim("Hand.R", to(0.35, 0.92, 0.10))
    z.aim("Arm.L", to(0.46, -0.66, 0.60)); z.aim("Fore.L", to(-0.40, 0.84, 0.36)); z.aim("Hand.L", to(-0.35, 0.92, 0.10))
    z.face("open,oh,worried")


def hugs(z):
    """A kid in her arms."""
    hovers(z, -6)
    z.turn("Head", "z", -10); z.turn("Head", "x", 7)
    z.aim("Arm.R", to(-0.40, -0.80, 0.44)); z.aim("Fore.R", to(0.72, 0.02, 0.70)); z.aim("Hand.R", to(0.95, 0.10, 0.25))
    z.aim("Arm.L", to(0.40, -0.80, 0.44)); z.aim("Fore.L", to(-0.66, 0.22, 0.72)); z.aim("Hand.L", to(-0.90, 0.30, 0.25))
    s = z.world("Spine")
    k = Folk("Kid0", (s.x - 0.01, s.z - 0.34, s.y - 0.24), 14, 0.40 / 0.62, 6, -8)
    for b, d in (("Fore.L", -34), ("Fore.R", -26), ("Hind.L", 46), ("Hind.R", 54), ("Head", -8)):
        k.bend(b, "x", d)
    z.face("happy,smile,calm")


POSES = {"waves": waves, "casts": casts, "cheers": cheers, "proud": proud, "afraid": afraid, "hugs": hugs}


# ------------------------------------------------------------------------------------------------ the pictures

def studio(samples, sky="#DCE8FF", strength=0.62):
    look.clear()
    look.gpu(samples)
    s = bpy.context.scene
    s.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Studio")
    s.world = w
    w.use_nodes = True
    n = w.node_tree.nodes["Background"]
    n.inputs[0].default_value, n.inputs[1].default_value = (*[vk.lin(v) for v in vk.rgb(sky)], 1), strength
    look.light("Key", (-2.2, -3.0, 2.7), 1.6, 130, (1.0, 0.95, 0.88))
    look.light("Fill", (2.8, -2.6, 1.0), 2.6, 34, (0.95, 0.92, 1.0)).visible_glossy = False
    look.light("Rim", (1.8, 2.4, 2.8), 1.3, 130, (0.85, 0.92, 1.0))
    look.light("Rim left", (-2.4, 2.0, 1.6), 1.3, 55, (1.0, 0.85, 0.95))


def camera(at, mid, height, w, h, lens=70, percent=100):
    s = bpy.context.scene
    c = bpy.data.objects.new("Picture camera", bpy.data.cameras.new("Picture camera"))
    s.collection.objects.link(c)
    s.camera = c
    c.data.lens, c.data.sensor_height, c.data.sensor_fit, c.data.clip_end = lens, 24, "VERTICAL", 200
    d = (Vector(at) - Vector(mid)).normalized() * height / (24 / lens)
    c.location = Vector(mid) + d
    c.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = w, h, percent
    return c


def shoot(name, a, clear=True):
    s = bpy.context.scene
    s.render.film_transparent = clear
    s.render.image_settings.color_mode = "RGBA" if clear else "RGB"
    p = os.path.join(a.to or OUT, name + ".png")
    os.makedirs(os.path.dirname(p), exist_ok=True)
    look.shoot(p)
    print("PICTURE", p)


def seen(p):
    """Where a point is in the picture (0 .. 1, from the upper left): for the light laid over it."""
    from bpy_extras.object_utils import world_to_camera_view
    q = world_to_camera_view(bpy.context.scene, bpy.context.scene.camera, Vector(p))
    return round(q.x, 4), round(1 - q.y, 4)


def scene(a, square):
    look.clear()
    garden.LAMPS.clear(); garden.FRONT.clear()
    garden.build(garden.HOURS["night"])
    garden.dress("night")
    s = bpy.context.scene
    x = 0.04 if square else 0.40
    z = her()
    draws(z, (x, -0.95, 0.30), -8, 1.24)
    tip = the_wand(z, to(-0.66, 0.74, 0.12), 1.35)
    for i, (dx, zz, turn, up) in enumerate(((-0.78, -1.35, 24, 0.0), (-0.06, -1.60, -4, 0.0), (0.74, -1.30, -24, 0.0))):
        k = Folk("Kid%d" % i, (x + dx, up, zz), turn, 0.92)
        k.bend("Head", "x", -16).bend("Ear.L", "z", 8).bend("Ear.R", "z", -8)
    if square:
        imp((-1.10, -0.02, -0.35), 26, "vee", 1, size=0.92)
        Folk("Snapper", (1.22, -0.02, -0.30), -24, 0.95, sign="ring").rune("ring")
    else:
        imp((-1.62, -0.02, -0.55), 28, "vee", 1)
        Folk("Snapper", (-2.55, -0.02, 0.10), 24, 1.05, sign="ring").rune("ring")
        t = Folk("TrollCrystal", (2.60, -0.04, 0.35), -22, 1.0)
        t.bend("Arm.L", "z", 16).bend("Arm.R", "z", -52).bend("Fore.R", "z", -20)
        t.rune("bolt", size=0.235).rune("dash", "Rune.R", 0.125, 0.03).rune("roof", "Rune.L", 0.125, 0.03)
        imp((1.60, -0.02, -0.72), -20, "bar", 1)
    # the moon big behind her
    k, mid = (1.75 if not square else 1.6), Vector((9.6 * x + 0.3, 56, 5.6))
    for n in ("Moon",):
        o = bpy.data.objects[n]
        o.matrix_world = Matrix.Translation(mid) @ Matrix.Scale(k, 4) @ Matrix.Translation((0, -56, -5.9))
    # a warm light on her from before, the moon's on her edges
    look.light("Her light", (-1.8, -4.4, 3.0), 1.4, 105, (1.0, 0.93, 0.84), (x, -0.95, 1.5))
    look.light("Her rim", (1.6, 1.4, 3.0), 1.2, 95, (0.75, 0.88, 1.0), (x, -0.95, 1.4))
    look.light("Low light", (0.6, -6.0, 1.0), 2.4, 62, (0.90, 0.92, 1.0), (0, 0.0, 0.5))
    look.gpu(a.samples)
    s.view_settings.view_transform = "Standard"
    s.cycles.max_bounces, s.cycles.transparent_max_bounces, s.cycles.sample_clamp_indirect = 5, 12, 4.0
    if square:
        camera((0.0, -9, 1.02), (0.0, -0.95, 1.52), 3.50, 1440, 1440, 50, a.percent)      # (room for the name above her)
    else:
        camera((0.0, -9, 1.02), (0.05, -0.95, 1.24), 2.86, 2560, 1440, 50, a.percent)
    bpy.context.view_layer.update()
    shoot("parts/" + ("square" if square else "poster"), a, False)
    print("PICTURE tip", *seen(tip))


def poses(a):
    for n, f in POSES.items():
        if a.only and n not in a.only.split(","):
            continue
        studio(a.samples)
        f(her())
        camera((-0.2, -6, 1.0), (0.0, 0, 0.98), 2.25, 1200, 1200, 70, a.percent)
        shoot("zana-pose-" + n, a)


def hero(a):
    studio(a.samples)
    waves(her())
    camera((-0.2, -6, 1.0), (0.0, 0, 0.94), 2.06, 1900, 2100, 70, a.percent)
    shoot("zana-hero", a)


def foes(a):
    studio(a.samples)
    imp((-1.70, 0, 0), 14, "vee", 1)
    Folk("Snapper", (-0.80, 0, 0), 8, sign="ring").rune("ring")
    imp((0.05, 0, 0.1), 0, "bar", -1)
    Folk("Lump", (0.95, 0, 0), -8, sign="roof").rune("roof", size=0.180)
    t = Folk("TrollCrystal", (2.15, 0, 0.3), -14)
    t.bend("Arm.L", "z", -14).bend("Arm.R", "z", 14).rune("bolt", size=0.235).rune("dash", "Rune.R", 0.125, 0.03).rune("roof", "Rune.L", 0.125, 0.03)
    camera((0.2, -8, 1.3), (0.42, 0, 0.94), 2.36, 2560, 1100, 70, a.percent)
    shoot("zana-foes", a)


def family(a):
    """Tundu's own: Dino, Pikturo!'s brush, Zana, Vishu!'s doll (each out of its own file, only read)."""
    import importlib.util
    q = importlib.util.spec_from_file_location("pal_pictures", os.path.join(HERE, "..", "paint", "pictures.py"))
    P = importlib.util.module_from_spec(q)
    q.loader.exec_module(P)
    p = P.scene(a.samples, "#FFF3DC", 0.55)
    P.floor("#F1DCB0")
    P.lights(1.6)
    p.paint(P.CORAL)
    p.pose(right=52, left=-46, bend_right=30, bend_left=10, hair=8, lean=2, turn=6, at=(-0.36, -0.86, 0), face="open,grin", size=0.98)
    rename = lambda k: [setattr(o, "name", k + o.name) for o in list(bpy.data.objects) if o.name.startswith(("eyes", "mouth", "brows"))]
    rename("Pal ")
    art = os.path.join(HERE, "..")
    P.bring(os.path.join(art, "vrapo", "vrapo.blend"), ["Dino"], 1.58, (-1.22, -0.40, 0), 22, "Cheer", 12)
    P.the_doll(1.58, (1.30, -0.50, 0), -16)
    rename("Other ")
    z = her()
    waves(z)
    z.stand((0.42, -0.55, 0.22), turn=-6, size=0.98)
    for o in [o for o in bpy.data.objects if o.name.startswith("Wand")]:      # (she has moved: the wand after her)
        bpy.data.objects.remove(o)
    the_wand(z, to(-0.30, 0.94, 0.16), 1.1, light=False)
    P.camera((0.0, -6, 1.75), (0.03, 0, 1.06), 2.95, 1920 * a.percent // 100, 1080 * a.percent // 100, 70)
    shoot("tundu-family", a, False)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("names", nargs="*", default=["poster"])
    ap.add_argument("--samples", type=int, default=64)
    ap.add_argument("--percent", type=int, default=100)
    ap.add_argument("--to", default="")
    ap.add_argument("--only", default="")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    for n in a.names or ["poster"]:
        {"poster": lambda a: scene(a, False), "square": lambda a: scene(a, True), "hero": hero, "poses": poses, "foes": foes, "family": family}[n](a)
