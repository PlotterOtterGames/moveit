"""The three home screens the user chooses from, and their boots (Blender 5.1, headless). homes.sh <picture> [--part 0.5] [--samples 48]
    row | rowboot1..3      thick cards on a stage, the chosen game's world behind them
    house | houseboot1..3  every game a room its people live in
    hand | handboot1..3    a hand of playing cards; Game Pass is a foil packet
The cards' pictures: cards.py, then ui.py cards. Signs and words are laid over the finished renders by ui.py."""
import json
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ART, "arcade", "looks"))
sys.path.insert(0, os.path.join(ART, "..", "tools", "branding"))
import bpy  # noqa: E402
import lk  # noqa: E402
import types  # noqa: E402
sys.modules.setdefault("PIL", types.SimpleNamespace(Image=None, ImageDraw=None))      # (Blender has none; the name's geometry needs none)
import logo  # noqa: E402
from lk import CORAL, CREAM, SKY, SUN, TAU, TEAL, Cage, Matrix, V, at, ease, grow, lathe, mix, ramp, rounded, spot, tone, vk  # noqa: E402

args, opt = lk.options()
OUT = os.path.abspath(os.path.join(ART, "..", "unity", "captures", "home-looks", "parts"))
FREE, PASS = ["vrapo", "vishu", "pikturo", "iks", "boks", "tenis"], ["dueli", "volejboll", "lunapark"]
NIGHT, GRAPE, LEAF, BLUE = "#141938", "#7B61FF", "#6FD66A", "#2B3570"


def link(o):
    bpy.context.scene.collection.objects.link(o)
    return o


def plain(name, colour, rough=0.6, coat=0.0, glow=0.0, metal=0.0, spec=0.4):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = m.node_tree.nodes["Principled BSDF"]
    n.inputs["Base Color"].default_value, n.inputs["Roughness"].default_value, n.inputs["Coat Weight"].default_value = (*lk.lin(colour), 1), rough, coat
    n.inputs["Metallic"].default_value, n.inputs["Specular IOR Level"].default_value = metal, spec
    if glow:
        n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = (*lk.lin(colour), 1), glow
    return m


def picture(path, shine=0.62, clear=False, power=1.0, coat=0.0, gamma=1.0):
    """A picture that mostly shines by itself (its colours stay) and takes a little of the light."""
    m = bpy.data.materials.new(os.path.basename(path))
    m.use_nodes = True
    nt = m.node_tree
    n = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(path, check_existing=True)
    t.extension = "EXTEND"
    nt.links.new(t.outputs[0], n.inputs["Emission Color"])
    d = nt.nodes.new("ShaderNodeMix")
    d.data_type = "RGBA"
    d.inputs["Factor"].default_value = 1 - shine
    d.inputs["A"].default_value = (0, 0, 0, 1)
    nt.links.new(t.outputs[0], d.inputs["B"])
    nt.links.new(d.outputs["Result"], n.inputs["Base Color"])
    n.inputs["Emission Strength"].default_value = shine * power
    n.inputs["Roughness"].default_value, n.inputs["Specular IOR Level"].default_value, n.inputs["Coat Weight"].default_value, n.inputs["Coat Roughness"].default_value = 0.5, 0.0, coat, 0.12
    if clear:
        nt.links.new(t.outputs[1], n.inputs["Alpha"])
    return m


def outline(w, h, r, seg=10):
    """A rectangle with round corners, from the lower right, against the clock."""
    out = []
    for cx, cz, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        out += [(cx + math.cos(math.radians(a0 + 90 * k / seg)) * r, cz + math.sin(math.radians(a0 + 90 * k / seg)) * r) for k in range(seg + 1)]
    return out


def slab(name, w, h, t, r, mat, bev=0.014, y=0.0):
    """A thick card: its front looks at -y."""
    rings = []
    for k in range(5):
        a = math.pi / 2 * k / 4
        rings.append((-t / 2 + bev - math.cos(math.pi / 2 - a) * 0 - bev * math.cos(a), bev * (1 - math.sin(a))))
    rings = rings + [(-a, b) for a, b in reversed(rings)]
    v, f = [], []
    n = 0
    for yy, inset in rings:
        o = outline(w - 2 * inset, h - 2 * inset, max(0.004, r - inset))
        n = len(o)
        v += [(x, y + yy, z) for x, z in o]
    for i in range(len(rings) - 1):
        f += [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for j in range(n)]
    f += [tuple(range(n - 1, -1, -1))[::-1], tuple(range((len(rings) - 1) * n, len(rings) * n))[::-1]]
    me = bpy.data.meshes.new(name)
    me.from_pydata(v, [], f)
    import bmesh
    b = bmesh.new(); b.from_mesh(me); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(me); b.free()
    for p in me.polygons:
        p.use_smooth = len(p.vertices) == 4
    me.materials.append(mat)
    return link(bpy.data.objects.new(name, me))


def face(name, w, h, r, mat, y, uv=None):
    """A flat picture with round corners at depth y; uv: how a place (x, z) reads the picture (0 .. 1)."""
    o = outline(w, h, r)
    me = bpy.data.meshes.new(name)
    me.from_pydata([(x, y, z) for x, z in o], [], [tuple(range(len(o)))])
    L = me.uv_layers.new(name="UV")
    uv = uv or (lambda x, z: (x / w + 0.5, z / h + 0.5))
    for i, q in enumerate(me.polygons[0].loop_indices):
        L.data[q].uv = uv(*o[me.loops[q].vertex_index])
    me.materials.append(mat)
    return link(bpy.data.objects.new(name, me))


class Card:
    """0.9 x 1.2 m; the figure stands before it on a layer of its own."""

    def __init__(self, game, deck=False, edge=CREAM, fig=True, back=False, thick=0.075, rim=0.020, ahead=0.085, shine=0.62):
        self.root = link(bpy.data.objects.new("Card " + game, None))
        w, h, r = 0.9, 1.2, 0.082
        parts = [slab("Slab " + game, w + 2 * rim, h + 2 * rim, thick, r + rim, plain("Edge " + game, edge, 0.42, 0.3))]
        p = "back" if back else game + ("_deck" if deck and fig else "_full" if deck else "_card")
        parts.append(face("Face " + game, w, h, r, picture(os.path.join(OUT, p + ".png"), shine, coat=0.25), -thick / 2 - 0.0015))
        if fig and not back:
            # its sheet: 1400 x 1700 to the card's 900 x 1200 at (250, 350)
            if deck:      # (drawn smaller into the cream frame)
                k, m = (900 - 92) / 900, 0
            else:
                k = 1.0
            W, H = 1.4 * k, 1.7 * k
            cz = (0.6 + 0.35 - 0.85) * k      # (the sheet's middle against the card's)
            me = bpy.data.meshes.new("Figure")
            me.from_pydata([(-W / 2, 0, cz - H / 2), (W / 2, 0, cz - H / 2), (W / 2, 0, cz + H / 2), (-W / 2, 0, cz + H / 2)], [], [(0, 1, 2, 3)])
            L = me.uv_layers.new(name="UV")
            for q, u in zip(me.polygons[0].loop_indices, ((0, 0), (1, 0), (1, 1), (0, 1))):
                L.data[q].uv = u
            me.materials.append(picture(os.path.join(OUT, game + "_fig.png"), 0.86, True))
            o = link(bpy.data.objects.new("Figure " + game, me))
            o.location.y = -thick / 2 - ahead
            parts.append(o)
        for o in parts:
            o.parent = self.root
        self.parts = parts

    def put(self, x, y, z, size=1.0, turn=0.0, lean=0.0, tip=0.0):
        """The middle of its foot; turn: + its face to the viewer's right; lean: its top to the right; tip: its top away from us."""
        self.root.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(-tip), 4, "X") @ Matrix.Rotation(math.radians(lean), 4, "Y") @ Matrix.Scale(size, 4) @ Matrix.Translation((0, 0, 0.62))
        return self


def logo3d(at_, size, mats, deep=0.5, only=None, drop=None):
    """The name in thick round strokes. size: a stroke's width in metres. mats: letters, figure, head. drop: letter -> how far it is moved (x, z, turn)."""
    els, box = logo.wordmark()
    mx, mz = (box[0] + box[2]) / 2, box[1]
    out = []
    for i, e in enumerate(els):
        if only and e.group not in only:
            continue
        dx, dz, tr = (drop or {}).get(e.group, (0, 0, 0))
        if isinstance(e, logo.Dot):
            bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=e.r * size)
            o = bpy.context.object
            for p in o.data.polygons:
                p.use_smooth = True
            pts = [(e.cx, e.cy)]
            o.location = V(at_) + V(((e.cx - mx + dx) * size, 0, (e.cy - mz + dz) * size))
            o.scale.y = 0.9
            o.data.materials.append(mats[e.role])
        else:
            c = bpy.data.curves.new("Letter", "CURVE")
            c.dimensions, c.bevel_depth, c.bevel_resolution, c.use_fill_caps = "3D", 0.5 * size, 8, True
            s = c.splines.new("POLY")
            P = e.points(4)
            s.points.add(len(P) - 1)
            for q, (x, y) in zip(s.points, P):
                q.co = ((x - mx + dx) * size, 0, (y - mz + dz) * size, 1)
            o = link(bpy.data.objects.new("Letter " + e.group, c))
            o.location = at_
            o.scale.y = 0.86
            c.materials.append(mats[e.role])
            for x, y in (P[0], P[-1]):      # round ends
                bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.5 * size)
                b = bpy.context.object
                for p in b.data.polygons:
                    p.use_smooth = True
                b.location, b.scale.y = V(at_) + V(((x - mx + dx) * size, 0, (y - mz + dz) * size)), 0.86
                b.data.materials.append(mats[e.role])
                out.append(b)
        out.append(o)
    return out


def box_of(name, a, size, mat, r=0.03, **k):
    p = Cage(name)
    rounded(p, a, size, r, "White", **k)
    o = p.finish(0)
    for i in range(len(o.data.materials)):
        o.data.materials[i] = mat
    return o


def look_at(eye, to, tall, w=1920, h=1080):
    """tall: metres from the picture's foot to its top at `to`."""
    d = (V(to) - V(eye)).length
    return lk.camera(eye, to, math.degrees(2 * math.atan(tall / 2 / d)), w, h)


SPOTS = {}


def spot_card(g, c):
    m = c.root.matrix_world
    bpy.context.view_layer.update()
    SPOTS[g] = [lk.seen(m @ V((x, -0.05, z))) for x, z in ((-0.45, 0.6), (0.45, 0.6), (0.45, -0.6), (-0.45, -0.6))]


def end(name, **k):
    json.dump(SPOTS, open(os.path.join(OUT, name + ".json"), "w"))
    bpy.context.scene.cycles.transparent_max_bounces = 32
    bpy.context.scene.render.image_settings.color_mode = "RGB"
    lk.shoot(os.path.join(OUT, name + ".png"), opt("--samples", 48), opt("--part", 0.5), **k)


# ------------------------------------------------------------------------------------------------ 1. the row

ORDER = ["volejboll", "lunapark", None, "vishu", "pikturo", "iks", "boks", "tenis", "dueli"]


def stage(colour="#F2B768", back=None, power=1.0):
    """A broad round step the cards stand on, the world behind it."""
    top, edge = mix(colour, "#FFFFFF", 0.10), mix(colour, "#8A4B3A", 0.12)
    p = Cage("Stage")
    prof = [(0.0, -0.9), (9.0, -0.9), (9.0, -0.06), (8.975, -0.018), (8.93, 0.0), (0.0, 0.0)]
    lathe(p, prof, n=220, mat="White")
    o = p.finish(0)
    m = plain("Stage", top, 0.34, 0.15)
    for i in range(len(o.data.materials)):
        o.data.materials[i] = m
    o.location = (0, 7.72, 0)
    if back:
        w, h = 16 * 0.78, 9 * 0.78
        me = bpy.data.meshes.new("World")
        me.from_pydata([(-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2)], [], [(0, 1, 2, 3)])
        L = me.uv_layers.new(name="UV")
        for q, u in zip(me.polygons[0].loop_indices, ((0, 0), (1, 0), (1, 1), (0, 1))):
            L.data[q].uv = u
        m = picture(back, 1.0, power=power)
        me.materials.append(m)
        o = link(bpy.data.objects.new("World", me))
        o.location = (0, 17.5, 1.24)
        o.visible_diffuse = o.visible_shadow = False


def row_lights(k=1.0):
    lk.world([(0, "#FFF1DE"), (1, "#DCEBFF")], 0.50 * k)
    lk.lamp("Key", (-2.8, -4.6, 5.2), 2.4, 330 * k, "#FFF1DC", (0, 0, 0.6))
    lk.lamp("Fill", (4.2, -4.2, 2.6), 3.0, 70 * k, "#E6F0FF", (0, 0, 0.6))


def row():
    lk.clear()
    stage(back=os.path.join(OUT, "vrapo_soft.png"))
    cs = {"vrapo": Card("vrapo", ahead=0.20).put(0, -0.55, 0, 1.0)}
    for (x, y), g in (((-0.98, 0.02), "lunapark"), ((-1.70, 0.30), "volejboll"), ((-2.44, 0.66), "dueli"), ((0.98, 0.02), "vishu"), ((1.70, 0.30), "pikturo"), ((2.44, 0.66), "iks")):
        cs[g] = Card(g, ahead=0.10, edge="#8E7DEB" if g in PASS else CREAM).put(x, y, 0, 0.68, turn=-11 * x / 1.7)
    row_lights()
    look_at((0, -8.2, 1.15), (0, -0.55, 0.585), 2.02)
    for g, c in cs.items():
        spot_card(g, c)
    end("row", exposure=0.0)


def night_stage():
    p = plain("Floor", "#1B2250", 0.30, 0.2)
    me = bpy.data.meshes.new("Floor")
    n, r_ = 24, 3.0
    pts = [(-20, 0)] + [(6 + r_ * math.sin(math.pi / 2 * i / n), r_ - r_ * math.cos(math.pi / 2 * i / n)) for i in range(n + 1)] + [(9, 30)]
    v = [(x, y, z) for y, z in pts for x in (-30, 30)]
    me.from_pydata(v, [], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(pts) - 1)])
    for q in me.polygons:
        q.use_smooth = True
    me.materials.append(p)
    link(bpy.data.objects.new("Floor", me))


LOGO = lambda: {"letters": plain("Letters", "#FFFFFF", 0.32, 0.5), "figure": plain("Kid", SUN, 0.30, 0.6, glow=0.18), "head": plain("Head", CORAL, 0.28, 0.6, glow=0.12)}


def boot_lights(k=1.0):
    lk.world([(0, "#5562B4"), (1, "#7F8BE0")], 0.75 * k)
    lk.lamp("Front", (0.5, -7.0, 1.6), 2.6, 260 * k, "#FFF6EA", (0, 0, 0.6))
    lk.lamp("Key", (-2.6, -4.6, 5.0), 2.0, 420 * k, "#FFF1DC", (0, 0, 0.5))
    lk.lamp("Rim", (3.4, 2.6, 3.6), 2.0, 260 * k, "#9CA8FF", (0, 0, 0.6))


def rowboot1():
    """A ball drops out of the dark."""
    lk.clear(); night_stage()
    m = LOGO()
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=0.135)
    o = bpy.context.object
    for p in o.data.polygons:
        p.use_smooth = True
    o.data.materials.append(m["head"])
    o.location, o.scale = (0.0, 0, 0.62), (0.94, 0.94, 1.10)
    lk.world([(0, "#1A2250"), (1, "#2A3470")], 0.35)
    lk.lamp("Spot", (0, -0.9, 4.6), 0.7, 170, "#FFE9CC", (0, 0, 0))
    look_at((0, -8.2, 1.05), (0, 0, 0.62), 2.06)
    end("rowboot1")


def rowboot2():
    """Where it bounces, letters jump up."""
    lk.clear(); night_stage()
    m = LOGO()
    logo3d((0.0, 0, 0.16), 0.115, m, only=("t", "u", "n", "d"), drop={"t": (0, 0, 0), "u": (0, 0.0, 0), "n": (0, 1.1, 0), "d": (0, -3.4, 0)})
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=0.095)
    o = bpy.context.object
    for p in o.data.polygons:
        p.use_smooth = True
    o.data.materials.append(m["head"])
    o.location, o.scale = (0.33, -0.02, 1.02), (0.96, 0.96, 1.08)
    boot_lights()
    look_at((0, -8.2, 1.05), (0, 0, 0.62), 2.06)
    end("rowboot2")


def rowboot3():
    """The kid has caught it; the cards jump up behind."""
    lk.clear(); night_stage()
    logo3d((0.0, -0.9, 0.24), 0.098, LOGO())
    for i, g in enumerate(("dueli", "lunapark", "iks", "vishu", "vrapo", "pikturo", "boks", "tenis", "volejboll")):
        x = (i - 4) * 0.62
        Card(g, ahead=0.10).put(x, 0.9 + 0.12 * abs(i - 4), (0.62, 0.40, 0.70, 0.50, 0.78, 0.46, 0.66, 0.36, 0.58)[i] - 0.05, 0.60, turn=-3 * (i - 4), lean=(6, -5, 4, -4, 3, 5, -4, 6, -6)[i])
    boot_lights(1.1)
    look_at((0, -8.2, 1.05), (0, 0, 0.66), 2.10)
    end("rowboot3")


# ------------------------------------------------------------------------------------------------ 2. the house

WIN = {}


def house_scene(hour="evening", lit=None, open_=None, sign=1.0, chosen="vrapo"):
    """hour: night | evening; lit: the windows with light; open_: with somebody in them."""
    lk.clear()
    rnd = random.Random(7)
    lit = lit if lit is not None else FREE + PASS
    open_ = open_ if open_ is not None else lit
    dark = hour == "night"
    wall = [("#F28E6B", "#F9B384"), ("#FFD06B", "#FFE09A"), ("#5FC3B4", "#8AD9C7"), ("#F08AA0", "#F8B0BC"), ("#6FA8E8", "#9CC6F2"), ("#FFB45E", "#FFCE8C")]
    white, stone = plain("Frame", "#FFF6E8", 0.6), plain("Stone", "#CBB8B4", 0.85)
    shine = plain("Chosen frame", "#FFD45A", 0.5, glow=0.9)
    dk = plain("Dark room", "#26305E", 0.35, 0.3)

    def window(g, x, z, w, y0):
        """Its foot's middle; w: the opening's width (3 : 4)."""
        k = w / 0.9
        h = 1.2 * k
        t, frame = (0.13, shine) if g == chosen else (0.10, white)
        for a, b, c, d in ((x - w / 2 - t / 2, z + h / 2, t, h + 2 * t), (x + w / 2 + t / 2, z + h / 2, t, h + 2 * t), (x, z + h + t / 2, w + 2 * t, t), (x, z - t / 2, w + 2 * t, t)):
            box_of("Frame", (-a, b, -(y0 - 0.05)), (c, d, 0.16), frame, 0.02)
        WIN[g] = (x, z, w)
        if g in lit:
            f = face("Room " + g, w, h, 0.004, picture(os.path.join(OUT, g + "_card.png"), 1.0, power=0.98 if g == chosen else 0.80), 0)
            f.location = (x, y0 - 0.02, z + h / 2)
            f.visible_shadow = False
        else:
            f = face("Room " + g, w, h, 0.004, dk, 0)
            f.location = (x, y0 - 0.02, z + h / 2)
        if g in open_:
            big = 1.20 if g == chosen else 1.0
            W, H = 1.4 * k * big, 1.7 * k * big
            me = bpy.data.meshes.new("Figure")
            me.from_pydata([(-W / 2, 0, -H / 2), (W / 2, 0, -H / 2), (W / 2, 0, H / 2), (-W / 2, 0, H / 2)], [], [(0, 1, 2, 3)])
            L = me.uv_layers.new(name="UV")
            for q, u in zip(me.polygons[0].loop_indices, ((0, 0), (1, 0), (1, 1), (0, 1))):
                L.data[q].uv = u
            me.materials.append(picture(os.path.join(OUT, g + "_fig.png"), 0.95 if g == chosen else 0.80, True))
            o = link(bpy.data.objects.new("Figure " + g, me))
            o.location = (x, y0 - (0.72 if g == chosen else 0.34), z + h / 2 + 0.1 * k * big + (big - 1) * h * 0.36)
            o.visible_shadow = g != chosen
        # the balcony: a white slab and thin bars, flowers on some
        box_of("Slab", (-x, z - 0.14, -(y0 - 0.36)), (w + 0.42, 0.12, 0.62), white, 0.03)
        p = Cage("Bars")
        n = int((w + 0.32) / 0.13)
        rail = 0.50 * k / 2.1
        for i in range(n + 1):
            a = x - w / 2 - 0.16 + (w + 0.32) * i / n
            p.tube([(-a, z - 0.08, -(y0 - 0.62)), (-a, z - 0.08 + rail, -(y0 - 0.62))], 0.0105, "White", around=6)
        p.tube([(-(x - w / 2 - 0.18), z - 0.08 + rail, -(y0 - 0.62)), (-(x + w / 2 + 0.18), z - 0.08 + rail, -(y0 - 0.62))], 0.024, "White", around=8)
        o = p.finish(0)
        if g in lit:
            d = bpy.data.lights.new("Glow", "POINT")
            d.energy, d.color, d.shadow_soft_size = (34 if g == chosen else 13), lk.lin("#FFD49A"), 0.35
            q = link(bpy.data.objects.new("Glow", d))
            q.location = (x, y0 - 0.42, z + h * 0.62)

    # the big house: six rooms, every one's wall another colour
    X0, PX, W1, BASE, PZ = -4.30, 2.46, 1.92, 0.62, 3.02
    y0 = 0.0
    for i, g in enumerate(("vrapo", "vishu", "pikturo", "iks", "boks", "tenis")):
        c, r = i % 3, 1 - i // 3
        x, z = X0 + PX * (c + 0.5), BASE + PZ * r
        col = wall[(i * 1 + (0 if r else 0)) % 6]
        q = Cage("Wall " + g)
        rounded(q, (-x, z + PZ / 2 - 0.12, -(y0 + 1.5)), (PX + 0.002, PZ + 0.002, 3.0), 0.002, paint=lambda p_, nn, i_, j_, col=col, z=z: mix(col[0], col[1], ease((p_.y - z) / PZ)))
        q.finish(0)
        # a big plain shape painted on it
        o = face("Painted", 1.0, 1.0, 0.49, plain("Paint " + g, mix(col[0], "#FFFFFF", 0.22), 0.9), 0)
        o.scale = (2.44 * 0.98, 1, 2.44 * 0.98)
        o.location = (x, y0 - 0.004, z + 2.55 / 2 + 0.05)
        window(g, x, z, W1, y0)
    HW = PX * 3
    box_of("Foot", (-(X0 + HW / 2), BASE / 2 - 0.20, -(y0 + 1.46)), (HW + 0.10, BASE + 0.12, 3.12), stone, 0.03)
    box_of("Roof", (-(X0 + HW / 2), BASE + 2 * PZ - 0.02, -(y0 + 1.42)), (HW + 0.34, 0.24, 3.4), white, 0.06)
    top = BASE + 2 * PZ + 0.10
    # its neighbour: three rooms one over another, Game Pass
    X1, W2, PZ2 = X0 + HW + 0.10, 1.55, 2.44
    PXT = 2.36
    for i, g in enumerate(PASS):
        z = BASE + PZ2 * (2 - i)
        q = Cage("Tower " + g)
        c0, c1 = (("#7B61FF", "#9A86FF"), ("#6C52E8", "#8A74FA"), ("#5E45D2", "#7B61FF"))[i]
        rounded(q, (-(X1 + PXT / 2), z + PZ2 / 2 - 0.12, -(y0 + 1.62)), (PXT, PZ2 + 0.002, 2.9), 0.002, paint=lambda p_, nn, i_, j_, z=z, c0=c0, c1=c1: mix(c0, c1, ease((p_.y - z) / PZ2)))
        q.finish(0)
        window(g, X1 + PXT / 2, z, W2, y0 + 0.17)
    box_of("Tower foot", (-(X1 + PXT / 2), BASE / 2 - 0.20, -(y0 + 1.6)), (PXT + 0.06, BASE + 0.12, 2.94), stone, 0.03)
    box_of("Tower roof", (-(X1 + PXT / 2), BASE + 3 * PZ2 - 0.02, -(y0 + 1.55)), (PXT + 0.26, 0.22, 3.1), white, 0.06)
    # the name on the roof, in neon
    m = {"letters": plain("Neon", "#FFF3DC", 0.4, glow=1.5 * sign + 0.02), "figure": plain("Neon kid", SUN, 0.4, glow=1.5 * sign + 0.02), "head": plain("Neon head", CORAL, 0.4, glow=1.7 * sign + 0.02)}
    sx = X0 + HW * 0.52
    logo3d((sx, 0.5, top + 0.30), 0.182, m)
    iron = plain("Iron", "#3A4274", 0.6)
    p = Cage("Struts")
    for a in (-1.75, -0.85, 0.05, 0.95, 1.75):
        p.tube([(-(sx + a), top - 0.05, -0.62), (-(sx + a), top + 1.05, -0.62)], 0.020, "Ink", around=6)
        p.tube([(-(sx + a), top + 0.85, -0.64), (-(sx + a), top - 0.02, -1.45)], 0.016, "Ink", around=6)
    for z in (0.38, 0.86):
        p.tube([(-(sx - 1.95), top + z, -0.64), (-(sx + 1.95), top + z, -0.64)], 0.018, "Ink", around=6)
    p.finish(0)
    if sign > 0.3:
        lk.lamp("Neon light", (sx, -0.2, top + 0.9), 2.6, 60 * sign, "#FFD9A0", (sx, 0.8, top))
    if sign > 0.3 and not dark:
        o = face("Game Pass", 2.1, 0.80, 0.16, picture(os.path.join(OUT, "sign.png"), 1.0, True, 1.0), 0)
        o.location = (X1 + PXT / 2, 0.02, BASE + 3 * PZ2 + 0.52)
        box_of("Sign back", (-(X1 + PXT / 2), BASE + 3 * PZ2 + 0.52, -0.11), (2.14, 0.84, 0.14), plain("Sign edge", "#4A36B8", 0.5), 0.06)
    # a water tank, an aerial, the washing between the two roofs
    p = Cage("Tank")
    lathe(p, [(0.40, 0.20), (0.42, 0.24), (0.42, 0.86), (0.36, 0.96), (0.0, 1.02)], at=(-(X0 + HW - 0.62), top, -1.3), n=30, paint=tone("#DCE6EC", 0.18, top, top + 1))
    for s in (-1, 1):
        p.tube([(-(X0 + HW - 0.62 + s * 0.28), top - 0.02, -1.2), (-(X0 + HW - 0.62 + s * 0.28), top + 0.24, -1.2)], 0.03, "Ink", around=6)
    tx = X1 + PXT * 0.70
    tt = BASE + 3 * PZ2 + 0.08
    p.tube([(-tx, tt, -1.0), (-tx, tt + 0.72, -1.0)], 0.018, "Ink", around=6)
    p.finish(0)
    d = Cage("Dish")
    lathe(d, [(0.0, 0.05), (0.18, 0.075), (0.30, 0.15), (0.31, 0.16), (0.18, 0.095), (0.0, 0.07)], n=30, paint=lambda *a: vk.rgb("#F4F1F6"))
    o = d.finish(0)
    o.matrix_world = Matrix.Translation((tx, 0.92, tt + 0.62)) @ Matrix.Rotation(math.radians(62), 4, "X") @ Matrix.Rotation(math.radians(20), 4, "Y")
    # the street: a low wall, trees, two lamps, small houses and hills behind
    x, y = lk.np.meshgrid(lk.np.linspace(-26, 26, 120), lk.np.linspace(-14, 60, 120))
    c = lk.np.array(vk.rgb("#D8B79A" if not dark else "#8F86A8"))[None, None] * lk.np.ones((*x.shape, 1))
    lk.sheet("Street", x, y, lk.np.zeros_like(x) - 0.14, c)
    for a, b, k, n_ in ((-6.6, 2.4, 0.86, "TreeRound"), (-8.6, 3.4, 1.05, "TreeRound"), (7.6, 2.0, 0.82, "TreeRound"), (9.3, 3.2, 1.05, "TreeRound"), (-5.0, -0.5, 0.72, "BushFlower"), (6.5, -0.4, 0.72, "BushFlower"), (-6.1, -0.4, 0.8, "Bush"), (7.7, -0.3, 0.8, "Bush"), (-7.6, -0.2, 0.7, "BushFlower"), (8.7, -0.2, 0.7, "BushFlower")):
        grow(n_, a, b, -0.14, 40 * a, k)
    for i, (a, w, h, col) in enumerate(((-12.6, 3.6, 5.2, "#8E7DB8"), (-9.2, 3.0, 4.2, "#A58BC0"), (9.8, 3.2, 4.8, "#9A84BC"), (13.2, 3.6, 5.8, "#8775B2"))):
        q = Cage("Far house")
        rounded(q, (-a, h / 2, -13.0), (w, h, 3), 0.05, paint=lambda p_, nn, i_, j_, col=col, h=h: mix(mix(col, "#4A3F86", 0.35), col, p_.y / h))
        q.finish(0)
        for r in range(int(h / 1.3)):
            for s in range(3):
                if rnd.random() < 0.6:
                    o = face("Lit", 0.42, 0.58, 0.02, plain("Lit", "#FFD98A", glow=0.9 if rnd.random() < 0.7 else 0.25), 0)
                    o.location = (a + (s - 1) * w * 0.29, 11.46, 0.8 + r * 1.25)
    for i, (a, b, w, h, col) in enumerate(((-15, 40, 15, 7.6, "#6D62B0"), (4, 46, 20, 9.6, "#7A6CBA"), (20, 42, 15, 8.0, "#6A5FAE"))):
        q = Cage("Hill")
        q.egg((-a, -1, -b), (w, h, 4), around=40, along=24, paint=lambda p_, nn, i_, j_, col=col: mix(col, "#C78FC0", ease(1 - p_.y / 9) * 0.55))
        q.finish(0)
    if dark:
        lk.world([(0.0, "#39407F"), (0.10, "#2B3270"), (0.35, "#1C2358"), (0.8, "#121640")], 0.62)
        lk.sun((0.4, -0.5, 0.8), 0.30, "#9DB0FF", 4)
    else:
        lk.world([(0.0, "#FFD3A6"), (0.05, "#FFB29C"), (0.13, "#D79AC8"), (0.27, "#8A84D6"), (0.75, "#4A58B8")], 1.0)
        lk.sun((-0.5, -0.75, 0.42), 2.3, "#FFD2A4", 5)
    for i in range(70):
        a, b = rnd.uniform(-20, 20), rnd.uniform(9.5, 17)
        o = face("Star", 1, 1, 0.49, STAR(), 0)
        k = rnd.uniform(0.03, 0.075)
        o.scale, o.location = (k, 1, k), (a, 50, b + 3)


def STAR():
    m = bpy.data.materials.get("Star")
    return m or plain("Star", "#FFFFFF", glow=1.0)


def house_camera(name, x=0.10, z=4.42, tall=9.25, **k):
    look_at((x, -26, 3.2), (x, 0, z), tall)
    for g, (a, b, w) in WIN.items():
        SPOTS[g] = [lk.seen((a + i * w / 2, 0, b + j * w / 0.75)) for i, j in ((-1, 1), (1, 1), (1, 0), (-1, 0))]
    end(name, **k)


def house():
    house_scene()
    house_camera("house")


def houseboot1():
    house_scene("night", lit=["boks"], open_=["boks"], sign=0.0, chosen="boks")
    house_camera("houseboot1")


def houseboot2():
    house_scene("night", lit=["boks", "vishu", "volejboll", "tenis"], open_=["boks", "vishu", "volejboll", "tenis"], sign=1.0, chosen="")
    house_camera("houseboot2", 0.0, 6.55, 5.2)


def houseboot3():
    house_scene("evening", lit=FREE + PASS, sign=1.0, chosen="")
    house_camera("houseboot3", -0.9, 3.72, 6.0)


# ------------------------------------------------------------------------------------------------ 3. the hand

def table(colour):
    """One colour everywhere, a soft round light on it."""
    me = bpy.data.meshes.new("Table")
    me.from_pydata([(-14, 1.6, -9), (14, 1.6, -9), (14, 1.6, 9), (-14, 1.6, 9)], [], [(0, 1, 2, 3)])
    me.materials.append(plain("Table", colour, 0.9, spec=0.1))
    link(bpy.data.objects.new("Table", me))


def fan(card, a, up=0.0, size=1.0, R=3.1, base=-2.62, y=0.0, turn=0.0):
    """a: degrees from upright, to the right."""
    r = math.radians(a)
    x, z = math.sin(r) * (R + up), base + math.cos(r) * (R + up)
    card.root.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(r, 4, "Y") @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Scale(size, 4)
    return card


def packet(at_, size=1.0, lean=0.0, opened=0.0):
    """A foil packet: a soft cushion, its two seams pressed flat."""
    w, h = 0.98, 1.36
    nu, nv = 61, 101
    v, f = [], []
    for s in (-1, 1):
        for j in range(nv):
            t = j / (nv - 1)
            z = (t - 0.5) * h
            seam = min(1, max(0, (min(t, 1 - t) - 0.055) / 0.16))
            for i in range(nu):
                u = i / (nu - 1) * 2 - 1
                puff = (1 - abs(u) ** 3.2) ** 0.6 * (seam ** 0.7)
                fold = 0.010 * math.sin(u * 9 + 3 * math.sin(t * 5)) * puff * (1 - abs(2 * t - 1)) + 0.012 * math.sin((u + 1) * 14) * math.exp(-((min(t, 1 - t) - 0.09) / 0.05) ** 2) * (1 - abs(u) ** 6)
                rib = 0.0035 * math.sin(z * 420) if min(t, 1 - t) < 0.055 else 0
                zz = z + (0.010 * (1 if (i % 2) else -1) if j in (0, nv - 1) else 0)
                v.append((u * w / 2 * (1 - 0.02 * seam), s * (0.004 + 0.085 * puff + fold + rib), zz))
    n = nu * nv
    for k in (0, 1):
        for j in range(nv - 1):
            for i in range(nu - 1):
                a = k * n + j * nu + i
                q = (a, a + 1, a + nu + 1, a + nu)
                f.append(q if k == 0 else q[::-1])
    me = bpy.data.meshes.new("Packet")
    me.from_pydata(v, [], f)
    L = me.uv_layers.new(name="UV")
    for p in me.polygons:
        p.use_smooth = True
        for q in p.loop_indices:
            c = me.vertices[me.loops[q].vertex_index].co
            L.data[q].uv = (c.x / w + 0.5, c.z / h + 0.5)
    m = bpy.data.materials.new("Foil")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(OUT, "packet.png"))
    nt.links.new(t.outputs[0], b.inputs["Base Color"])
    b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value, b.inputs["Coat Weight"].default_value = 0.55, 0.30, 0.5
    nt.links.new(t.outputs[0], b.inputs["Emission Color"])
    b.inputs["Emission Strength"].default_value = 0.22
    me.materials.append(m)
    o = link(bpy.data.objects.new("Packet", me))
    o.matrix_world = Matrix.Translation(at_) @ Matrix.Rotation(math.radians(lean), 4, "Y") @ Matrix.Scale(size, 4)
    return o


def hand_lights(k=1.0):
    lk.world([(0, "#FFF6EA"), (1, "#FFFFFF")], 0.62 * k)
    lk.lamp("Key", (-2.6, -5.0, 4.4), 2.2, 430 * k, "#FFF6E8", (0, 0, 0))
    lk.lamp("Fill", (4.0, -4.6, 1.6), 3.0, 70 * k, "#EAF1FF", (0, 0, 0))


def hand():
    lk.clear()
    table("#FFAE36")
    c = Card("vrapo", deck=True, ahead=0.16, thick=0.03, rim=0.0, edge="#FFF7E8")
    c.root.matrix_world = Matrix.Translation((-0.44, -0.75, 0.10)) @ Matrix.Rotation(math.radians(-3), 4, "Y") @ Matrix.Scale(1.05, 4)
    for i, (g, a) in enumerate((("vishu", 14), ("pikturo", 24.5), ("iks", 35), ("boks", 45.5), ("tenis", 56))):
        c = Card(g, deck=True, fig=False, thick=0.022, rim=0.0, edge="#FFF7E8")
        r = math.radians(a)
        c.root.matrix_world = Matrix.Translation((-0.36 + math.sin(r) * 2.10, 0.25 - 0.05 * i, -2.30 + math.cos(r) * 2.10)) @ Matrix.Rotation(r, 4, "Y") @ Matrix.Scale(0.82, 4)
    for i, (g, x, z, a) in enumerate((("lunapark", -1.70, 0.36, -16), ("volejboll", -1.47, 0.46, -4), ("dueli", -1.22, 0.40, 9))):
        c = Card(g, deck=True, fig=False, thick=0.022, rim=0.0, edge="#FFF7E8")
        c.root.matrix_world = Matrix.Translation((x, 0.75 - 0.05 * i, z)) @ Matrix.Rotation(math.radians(a), 4, "Y") @ Matrix.Scale(0.46, 4)
    packet((-1.45, 0.20, -0.16), 0.70, -5)
    hand_lights()
    look_at((0, -9, 0.1), (0, 0, 0.0), 2.06)
    end("hand")


def handboot1():
    """A deck, face down."""
    lk.clear(); table("#232B5E")
    rnd = random.Random(2)
    for i in range(9):
        c = Card("vrapo", back=True, thick=0.026, rim=0.0, edge="#FFF7E8")
        c.root.matrix_world = Matrix.Translation((rnd.uniform(-0.01, 0.01) + 0.010 * i, 0.4 - 0.032 * i, 0.012 * i - 0.05)) @ Matrix.Rotation(math.radians(rnd.uniform(-2, 2)), 4, "Y") @ Matrix.Scale(0.95, 4)
    hand_lights(0.8)
    look_at((0, -9, 0.1), (0, 0, 0.0), 2.06)
    end("handboot1")


def handboot2():
    """Shaken: the cards fly up and turn over."""
    lk.clear(); table("#5A4BC8")
    P = [("vrapo", -1.32, 0.50, -24, 28, 0), ("vishu", -0.62, 0.66, 14, -34, 0), ("pikturo", 0.10, 0.36, -10, 22, 0), ("iks", 0.84, 0.62, 20, -26, 0), ("boks", 1.42, 0.26, -16, 34, 0),
         ("tenis", -1.52, -0.42, 18, 0, 1), ("dueli", -0.72, -0.30, -20, 24, 0), ("volejboll", 0.02, -0.56, 12, 0, 1), ("lunapark", 0.80, -0.30, -14, -30, 0)]
    for i, (g, x, z, a, t, b) in enumerate(P):
        c = Card(g, deck=True, fig=False, back=bool(b), thick=0.026, rim=0.0, edge="#FFF7E8")
        c.root.matrix_world = Matrix.Translation((x * 1.05, 0.1 - 0.12 * (i % 3), z)) @ Matrix.Rotation(math.radians(a), 4, "Y") @ Matrix.Rotation(math.radians(t), 4, "Z") @ Matrix.Rotation(math.radians(t * 0.3), 4, "X") @ Matrix.Scale(0.62, 4)
    hand_lights()
    look_at((0, -9, 0.1), (0, 0, 0.0), 2.06)
    end("handboot2")


def handboot3():
    """They land; the name before them."""
    lk.clear(); table("#FF7A5C")
    for i, g in enumerate(("lunapark", "tenis", "iks", "vishu", "vrapo", "pikturo", "boks", "volejboll", "dueli")):
        c = Card(g, deck=True, fig=False, thick=0.026, rim=0.0, edge="#FFF7E8")
        r = math.radians((i - 4) * 11.5)
        c.root.matrix_world = Matrix.Translation((math.sin(r) * 2.2, 0.5 - 0.04 * i, -1.82 + math.cos(r) * 2.2)) @ Matrix.Rotation(r, 4, "Y") @ Matrix.Scale(0.74, 4)
    m = LOGO()
    logo3d((0.0, -0.9, -0.78), 0.088, m)
    hand_lights()
    look_at((0, -9, 0.1), (0, 0, 0.0), 2.06)
    end("handboot3")


globals()[args[0]]()
