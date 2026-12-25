"""One small stage a game for the home screen's cards (Blender 5.1, headless): the game's own character before a set in the game's own colours.
    cards.sh <game> [--part 0.5] [--samples 48] [--wide]      -> unity/captures/home-looks/parts/<game>_{bg,fig[,shade][,wide]}.png
Everything is drawn on a sheet of 1400 x 1700 whose card is the window (250, 350) .. (1150, 1550): the figure is a layer of its own, so it can step out of its card.
Characters come out of the other games' own .blend files (only read)."""
import importlib.util
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ART, "arcade", "looks"))
import bpy  # noqa: E402
import numpy as np  # noqa: E402
import lk  # noqa: E402
from lk import CORAL, CREAM, SKY, SUN, TAU, TEAL, Cage, Matrix, V, at, ease, grow, lathe, mix, ramp, rounded, spot, tone, vk  # noqa: E402

args, opt = lk.options()
NAME, PART, SAMPLES = args[0], opt("--part", 0.5), opt("--samples", 40)
OUT = os.path.abspath(os.path.join(ART, "..", "unity", "captures", "home-looks", "parts"))
W, H = 1400, 1700
FIG, SETS = set(), None
WIDER = 0.0      # metres more for Vrapo!'s path, to either side


def load(name, *path):
    """A module by its file (half of the games have a kit.py)."""
    s = importlib.util.spec_from_file_location(name, os.path.join(ART, *path))
    m = importlib.util.module_from_spec(s)
    sys.modules[name] = m
    s.loader.exec_module(m)
    return m


class figure:
    """Whatever is made inside belongs to the figure's layer."""

    def __enter__(self):
        self.before = set(bpy.data.objects)

    def __exit__(self, *a):
        FIG.update(o for o in bpy.data.objects if o not in self.before)


def view(mid, tall, eye_up=0.0, fov=22, side=0.0, roll=0.0):
    """tall: metres from the card's foot to its top, where the figure stands; mid: the card's middle."""
    sheet = tall * H / 1200
    m = V(mid) + V((0, 0, sheet * 100 / H))
    d = sheet / 2 / math.tan(math.radians(fov) / 2)
    e = m + V((side, -d, eye_up))
    return lk.camera(e, m, fov, W, H, roll)


def turned_round():
    """The whole set the other way (what's made in Unity's axes looks away from our camera)."""
    bpy.context.view_layer.update()
    for o in list(bpy.data.objects):
        if o.parent is None:
            o.matrix_world = Matrix.Rotation(math.pi, 4, "Z") @ o.matrix_world
    bpy.context.view_layer.update()


def shoot(kind, **k):
    lk.shoot(os.path.join(OUT, f"{NAME}_{kind}.png"), SAMPLES, PART, **k)


def layers(catch=None, wide=None, **k):
    s = bpy.context.scene
    s.render.image_settings.color_mode = "RGBA"
    s.cycles.transparent_max_bounces = 24
    everything = [o for o in bpy.data.objects if o.type in ("MESH", "CURVE")]
    was = {o.name: o.visible_camera for o in everything}
    if "--fig" not in args:
        for o in everything:
            o.visible_camera = was[o.name] and o not in FIG
        s.render.film_transparent = False
        shoot("bg", **k)
    if "--bg" not in args:
        for o in everything:      # (what stands before the figure cuts it)
            o.visible_camera = o in FIG or was[o.name]
            o.is_holdout = o not in FIG
        s.render.film_transparent = True
        shoot("fig", **k)
        for o in everything:
            o.is_holdout = False
        if catch is not None:      # (a set that shines by itself takes no shadow: the shadow is a layer)
            for o in everything:
                o.visible_camera = False
            me = bpy.data.meshes.new("Catcher")
            me.from_pydata([(-30, -30, catch), (30, -30, catch), (30, 30, catch), (-30, 30, catch)], [], [(0, 1, 2, 3)])
            c = bpy.data.objects.new("Catcher", me)
            c.is_shadow_catcher = True
            s.collection.objects.link(c)
            shoot("shade", **k)
            bpy.data.objects.remove(c)
    if wide and "--wide" in args:
        for o in everything:
            o.visible_camera = was[o.name]
            o.hide_render = o.hide_render or o in FIG or o.name.startswith("Log")
        s.render.film_transparent = False
        lk.camera(*wide, 1920, 1080)
        shoot("wide", **k)


# ------------------------------------------------------------------------------------------------ the games

def vrapo():
    lk.clear()
    rnd = random.Random(4)
    x, y = np.meshgrid(np.linspace(-46, 46, 420), np.linspace(-8, 90, 520))
    bend = 1.6 * np.sin((y + 4) * 0.10) * np.clip((y - 2) / 14, 0, 1)
    off = np.abs(x - bend) + 0.22 * lk.cloudy(x * 1.4, y * 1.4, 2)
    off = off - WIDER
    path = 1 - lk.smooth(1.55, 1.95, off)
    z = 0.05 * lk.cloudy(x * 0.5, y * 0.5, 1) + 0.55 * lk.smooth(3.0, 9, np.abs(x - bend)) * (1 + 0.5 * lk.cloudy(x * 0.22, y * 0.22, 4))
    z = z * (1 - path)
    col = lambda *cs: np.array([vk.rgb(c) for c in cs])
    g0, g1, g2 = col("#3E9A3E", "#79CC4B", "#B5E260")
    t = (0.5 + 0.5 * lk.cloudy(x * 0.35, y * 0.35, 7))[..., None]
    grass = g0 * (1 - t) + g1 * t
    e = np.exp(-((off - 2.15) / 0.35) ** 2)[..., None]
    grass = grass * (1 - 0.7 * e) + g2 * 0.7 * e
    s0, s1 = col("#F2B768", "#D98E4C")
    u = (0.5 + 0.5 * lk.cloudy(x * 1.1, y * 0.8, 9))[..., None]
    sand = s0 * (1 - 0.55 * u) + s1 * 0.55 * u
    p = path[..., None]
    lk.sheet("Ground", x, y, z, grass * (1 - p) + sand * p)
    ground = lambda a, b: 0.05 + 0.5 * float(lk.smooth(3.0, 9, abs(a)))
    # the volcano: a broad cone with ribs, its fire running down
    q = Cage("Volcano")
    n, rows = 64, []
    prof = [(27, -2), (20, 2.2), (13.6, 7.0), (8.6, 12.4), (5.4, 17.2), (3.9, 20.0), (3.5, 20.6), (2.9, 20.2), (2.2, 18.6), (0, 18.4)]
    for i, (r, h) in enumerate(prof):
        rows.append([(math.cos(TAU * j / n) * r * (1 + (0.075 * math.sin(j * TAU / n * 9 + h * 0.16) + 0.05 * spot((math.cos(TAU * j / n) * 2, h * 0.12, math.sin(TAU * j / n) * 2), 1.6, 3)) * (i < 6)), h + 0.35 * math.sin(j * 1.9) * (i in (5, 6)), math.sin(TAU * j / n) * r) for j in range(n)] if r else [(0, h, 0)])
    def rock(p_, nn, i, j):
        a = math.atan2(p_.z, p_.x)
        base = ramp([(0, "#8C4B57"), (0.35, "#B5604F"), (0.75, "#D98455"), (1, "#F2A765")], p_.y / 22 + 0.22 * nn.x * -1 + 0.10 * spot(p_, 0.5, 2))
        for c, w, end in ((1.22, 0.050, 3.0), (1.62, 0.085, 6.5), (2.08, 0.045, 9.0)):
            k = ease((w * (1 + p_.y / 30) - abs(a - c - 0.05 * math.sin(p_.y * 0.8 + c * 5))) / 0.05 + 0.5) * ease((p_.y - end) / 2.5)
            base = mix(base, ramp([(0, "#FF6A3A"), (1, "#FFD257")], (p_.y - end) / 13), k)
        return mix(base, "#FFD257", 1 if i >= 8 else 0)
    q.rows(rows, paint=rock)
    o = q.finish(1)
    at(o, 7.6, 60, 0, 0, 0.50)
    for i, (a, b, c, r) in enumerate(((7.5, 60, 11.2, 0.9), (8.2, 60.3, 12.3, 1.2), (7.0, 60.6, 13.6, 1.5), (8.6, 61, 15.2, 1.9), (7.2, 61.5, 17.2, 2.4))):
        k = Cage("Smoke %d" % i)
        k.egg((0, 0, 0), (r, r * 0.86, r), around=24, along=16, paint=lambda p_, nn, i_, j_: mix("#F2B9A4", "#FFF4E6", ease(0.45 + 0.55 * nn.y + 0.2 * nn.z)))
        at(k.finish(1), a, b, c)
    for i, (a, b, c, k) in enumerate(((-13, 84, 19, 0.8), (17, 88, 22, 0.9), (-3, 90, 27, 0.6))):
        grow(f"Cloud{i}", a, b, c, 0, k)
    # the jungle on both sides, big leaves near
    for i in range(150):
        b = 1.6 + 60 * (i / 150) ** 1.35
        s = rnd.choice((-1, 1))
        d = WIDER + rnd.uniform(2.6, 5.4) + b * rnd.uniform(0.02, 0.30)
        if s > 0 and b > 5:
            d += 0.10 * b
        n_ = rnd.choice(("Palm", "PalmTall", "TreeFern", "TreeFernTall", "Araucaria", "TreeRound", "CycadBig") if d > 4.2 else ("FernBig", "GiantLeafBig", "Cycad", "Bush", "BushFlower", "FernBig", "CycadBig", "GiantLeaf"))
        grow(n_, s * d + 1.6 * math.sin((b + 4) * 0.1) * min(1, max(0, (b - 2) / 14)), b, ground(s * d, b) - 0.04, rnd.uniform(0, 360), rnd.uniform(0.85, 1.25))
    for i in range(80):
        b, s = rnd.uniform(0.6, 16), rnd.choice((-1, 1))
        d = WIDER + rnd.uniform(1.9, 3.2)
        grow(rnd.choice(("FlowersA", "FlowersB", "Fern", "GrassTall", "Tuft", "Tuft", "Mushrooms", "RockSmall")), s * d + 1.6 * math.sin((b + 4) * 0.1) * min(1, max(0, (b - 2) / 14)), b, 0.02, rnd.uniform(0, 360), rnd.uniform(0.7, 1.1))
    for a, b, n_, k in ((-2.05, 1.2, "GiantLeafBig", 0.8), (2.0, 1.4, "FernBig", 1.0), (-1.55, 0.2, "FlowersB", 0.9), (1.5, 0.1, "FlowersA", 1.0), (-2.9, 4.6, "PalmTall", 1.0), (-2.7, 8.5, "TreeFernTall", 1.1)):
        grow(n_, a, b, 0.0, 40 * a, k)
    grow("Log", 0, 0.35, 0.0, 0, 0.92)
    with figure():
        d = lk.Dino("Jump", 9)
        d.stand(Matrix.Translation((-0.20, -0.60, 0.86)) @ Matrix.Rotation(math.radians(-20), 4, "Z") @ Matrix.Rotation(math.radians(-6), 4, "X") @ Matrix.Scale(1.08, 4))
    lk.world([(0.0, "#FFE9C4"), (0.10, "#FFD9A6"), (0.30, "#A9DDF2"), (0.8, "#4FAAE8")], 0.95)
    lk.sun((-0.55, -0.55, 0.60), 3.8, "#FFE2B0", 2.0)
    lk.haze("#FFE3BE", 14, 120, 0.52)
    lk.lamp("Fill", (2.4, -5.0, 2.2), 2.6, 60, "#FFF1E0", (0, 0, 1.2))
    lk.lamp("Rim", (2.0, 2.6, 3.4), 1.6, 120, "#FFE9B8", (0, 0, 1.4))
    view((0, 0, 1.36), 2.72, 0.30, 36)
    layers(wide=((0.3, 0.9, 1.9), (-7.0, 60, 9.0), 40), exposure=0.05)


def dolls(items, colours, arms, turn=0.0, face=("open", "grin"), scale=1.0, at_=(0, 0, 0)):
    """Vishu!'s doll in her clothes, as art/paint/pictures.py poses her."""
    sys.path.insert(0, os.path.join(ART, "dress"))
    dl = load("dress_look", "dress", "look.py")
    before = set(bpy.data.objects)
    dl._build(["@" + i for i in items])
    obs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in obs:
        for i in items:
            if o.name.startswith(i) and i != "doll":
                o["item"] = i
    dl.tint(colours)
    j = dl.ties.turned(dl.ties.person(doll=True, **arms), math.radians(turn))
    M = dl.ties.bones(j, yaw=math.radians(turn), wide_s=0.335, wide_h=0.215, head_scale=dl.ties.DOLL_HEAD)
    made = []
    for o in obs:
        o.hide_render = True
        if o.name.startswith("body for") or (o.get("shows") and o.name not in ("doll.eyes " + face[0], "doll.mouth " + face[1])):
            continue
        c = dl.pose(o, M)
        c.hide_render = False
        made.append(c)
    for o in obs:
        bpy.data.objects.remove(o)
    lo = min(v.co.z for c in made for v in c.data.vertices)
    hold = bpy.data.objects.new("Holds", None)
    bpy.context.scene.collection.objects.link(hold)
    for c in made:
        c.parent = hold
    hold.matrix_world = Matrix.Translation(at_) @ Matrix.Scale(scale, 4) @ Matrix.Translation((0, 0, -lo))
    return made


def studio(sky="#FFF3EA", strength=0.75, power=1.0, rim="#FFF7EA"):
    lk.world([(0, sky), (1, sky)], strength)
    k = lk.lamp("Key", (-3.2, -4.4, 5.0), 2.6, 430 * power, "#FFF4E6", (0, 0, 1.0))
    f = lk.lamp("Fill", (4.0, -4.0, 2.2), 3.4, 130 * power, "#EAF1FF", (0, 0, 1.0))
    f.visible_glossy = False
    lk.lamp("Rim", (2.4, 2.4, 3.8), 1.8, 230 * power, rim, (0, 0, 1.2))
    return k


def vishu():
    lk.clear()
    with figure():
        dolls(["doll", "dollhair", "top_princess", "bottom_ballgown", "head_tiara"], {"dollhair": "#5C3829", "top_princess": "#F06FA6", "bottom_ballgown": "#F58ABB"},
              dict(lu=0.55, lf=0.95, ru=2.25, rf=2.75), 0.0)
    studio("#FFEFF3", 0.80, 0.85)
    view((0, 0, 1.62), 3.98)
    b = [o for o in FIG if o.type == "MESH"]
    lo, hi = min((o.matrix_world @ V(c)).z for o in b for c in o.bound_box), max((o.matrix_world @ V(c)).z for o in b for c in o.bound_box)
    print("NOTE doll", lo, hi)
    args.append("--fig")
    layers()


def pikturo():
    lk.clear()
    P = load("pal_pictures", "paint", "pictures.py")
    p = P.scene(SAMPLES, "#FFF3DC", 0.55)
    P.floor("#FFD056")
    P.lights(1.35)
    with figure():
        pass
    FIG.update(o for o in bpy.data.objects if o.type in ("MESH", "ARMATURE") and o.name != "Floor")
    p.paint(P.CORAL)
    p.pose(right=30, left=52, bend_right=22, bend_left=16, hair=-24, lean=-24, legs=(34, -26), splay=8, turn=-6, at=(0.26, 0.0, 0.30), face="open,grin", nod=-8, size=1.06)
    t = p.tip()
    with figure():
        P.stroke("Stroke", [(-0.62, 0.30), (-0.30, 0.52), (-0.52, 0.98), (-0.36, 1.52), (0.02, 1.98), (0.36, 1.84), (0.30, 1.60), (t.x + 0.02, t.z + 0.02)], P.CORAL, wide=0.30, dry=0.22)
    P.drops((0.50, P.WALL - 0.02, 1.55), P.CORAL, 3, 5, 0.045, 0.16)
    P.drops((-0.52, P.WALL - 0.02, 1.62), P.CORAL, 5, 4, 0.05, 0.16)
    bpy.data.objects.remove(bpy.context.scene.camera)
    view((0.0, 0, 0.98), 2.02, 0.25)
    layers()


def cross(P, x, z, size, colour, turn=0.0, wide=0.20, y=0.0, seed=1):
    """An X of wet paint."""
    r = math.radians(turn)
    f = lambda a, b: (x + (a * math.cos(r) - b * math.sin(r)) * size, z + (a * math.sin(r) + b * math.cos(r)) * size)
    out = [P.stroke("X", [f(-0.5, 0.5), f(-0.05, 0.02), f(0.5, -0.5)], colour, wide * size * 1.6, 0.05, seed), P.stroke("X", [f(0.5, 0.52), f(0.02, 0.0), f(-0.5, -0.48)], colour, wide * size * 1.6, 0.05, seed + 1)]
    out[1].location.y -= 0.02
    for o in out:
        o.location.y += y - P.WALL
        o.data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.22
        o.data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Coat Weight"].default_value = 0.7
        so = o.modifiers.new("Thick", "SOLIDIFY")
        so.thickness = 0.03
    return out


def iks():
    lk.clear()
    P = load("pal_pictures", "paint", "pictures.py")
    RED = "#F0382E"
    plain = lambda n, c, r=0.85: P.stuff(n, c, r, 0.0)
    # the booth: mint walls, a white paper that runs up behind them, the orange curtain drawn to one side
    P.WALL = 1.5
    f = P.floor("#E9F3EC", 5.2)
    me = bpy.data.meshes.new("Wall")
    me.from_pydata([(-20, 1.9, -1), (20, 1.9, -1), (20, 1.9, 9), (-20, 1.9, 9)], [], [(0, 1, 2, 3)])
    o = bpy.data.objects.new("Wall", me); bpy.context.scene.collection.objects.link(o); me.materials.append(plain("Mint", "#7FD6BC"))
    n, h = 240, 2
    for s in (-1, 1):
        x0 = 0.90
        v, fc = [], []
        for i in range(n):
            u = i / (n - 1)
            x = s * (x0 + u * 1.5)
            y = 0.75 + 0.085 * math.sin(u * 44) + 0.03 * math.sin(u * 91 + 1)
            v += [(x, y, -0.05), (x, y + 0.02 * math.sin(u * 30), 5.0)]
        fc = [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(n - 1)]
        me = bpy.data.meshes.new("Curtain"); me.from_pydata(v, [], fc)
        for q in me.polygons:
            q.use_smooth = True
        o = bpy.data.objects.new("Curtain", me); bpy.context.scene.collection.objects.link(o); me.materials.append(plain("Curtain", "#FF9E2C", 0.7))
    cross(P, -0.34, 2.36, 0.50, RED, 8, y=1.42, seed=3); cross(P, 0.52, 2.62, 0.44, RED, -10, y=1.42, seed=7); cross(P, 0.02, 1.30, 0.34, RED, 12, y=1.42, seed=11)
    with figure():
        a = lk.Kid("Drita", 3, shirt="#FFC93C", shorts="#3C7DD2")
        a.turn("Chest", "z", 12); a.aim("Head", (-0.12, 1, 0.10))
        a.arm("L", (0.74, 0.66, 0.1), (0.42, 0.90, 0.1)); a.arm("R", (-0.95, 0.20, 0.15), (-0.55, 0.82, 0.25))
        a.leg("L", (0.52, -0.84, 0.1), (0.30, -0.95, -0.1)); a.leg("R", (-0.30, -0.95, 0.05), (-0.22, -0.97, -0.05))
        a.stand(Matrix.Translation((-0.42, 0.10, 0.02)) @ Matrix.Rotation(math.radians(8), 4, "Z") @ Matrix.Scale(1.08, 4))
        b = lk.Kid("Luan", 2, shirt="#7B61FF", shorts="#FFF6E3")
        b.turn("Chest", "z", -26); b.aim("Head", (0.36, 1, 0.05))
        b.arm("L", (0.96, -0.10, 0.2), (0.86, 0.50, 0.1)); b.arm("R", (-0.62, 0.70, 0.35), (-0.10, 0.98, 0.2))
        b.leg("L", (0.72, -0.60, 0.40), (0.42, -0.80, -0.45)); b.leg("R", (0.06, -1, 0.05), (0.02, -1, -0.02))
        b.stand(Matrix.Translation((0.40, -0.10, 0.02)) @ Matrix.Rotation(math.radians(-10), 4, "Z") @ Matrix.Scale(1.10, 4))
        cross(P, -0.86, 1.98, 0.46, RED, -14, y=-0.50, seed=21); cross(P, 0.92, 0.36, 0.40, RED, 10, y=-0.60, seed=25); cross(P, -0.10, 0.22, 0.32, RED, 20, y=-0.75, seed=31)
    studio("#F4FFFA", 0.70, 0.85)
    view((0, 0, 1.10), 2.36, 0.2)
    layers()


def boks():
    sys.path.insert(0, os.path.join(ART, "boks"))
    sys.modules.pop("kit", None)
    import kit
    import scenes
    kit.clear()
    scenes.night()
    scenes.hide("rope near", "post near")
    turned_round()
    with figure():
        scenes.put("You", (0, 0, 0), 0, ((0.30, 0.98, 0.40, -58, -8), (-0.25, 0.80, 1.55, 16, 26)), head=(-3, -4, -5), lean=-0.05, look=4)
    kit.sky
    lk.lamp("Face", (-1.6, -4.4, 2.2), 1.4, 90, "#FFF0DC", (0, 0, 1.1))
    view((0, 0, 0.86), 1.74, -0.06, 34)
    layers(exposure=0.12)


def shoes(kid, colour):
    """Volejboll!'s people are barefoot on their beach."""
    o = kid.skin[0]
    feet = {g.index for g in o.vertex_groups if g.name.startswith("Foot")}
    low = {g.index for g in o.vertex_groups if g.name.startswith("LowerLeg")}
    on = {v.index for v in o.data.vertices if sum(g.weight for g in v.groups if g.group in feet) > 0.35}
    m = bpy.data.materials.new("Shoe"); m.use_nodes = True
    n = m.node_tree.nodes["Principled BSDF"]
    n.inputs["Base Color"].default_value, n.inputs["Roughness"].default_value = (*lk.lin(colour), 1), 0.6
    o.data.materials.append(m)
    for f in o.data.polygons:
        if all(v in on for v in f.vertices):
            f.material_index = len(o.data.materials) - 1


def racket():
    p = Cage("Racket")
    ring = [(math.cos(TAU * i / 48) * 0.150, 0.66 + math.sin(TAU * i / 48) * 0.192, 0) for i in range(49)]
    p.tube(ring, 0.0155, around=10, caps=False, paint=lambda q, n, i, j: mix("#C93B32", "#FF6B55", ease(0.5 + 0.5 * n.z + 0.3 * n.y)))
    for s in (-1, 1):
        p.tube([(s * 0.075, 0.496, 0), (s * 0.040, 0.40, 0), (s * 0.010, 0.31, 0)], 0.0135, around=8, paint=lambda q, n, i, j: mix("#C93B32", "#FF6B55", ease(0.5 + 0.5 * n.z)))
    p.tube([(0, 0.33, 0), (0, 0.27, 0)], 0.016, "Cream", around=10)
    p.tube([(0, 0.27, 0), (0, 0.0, 0), (0, -0.01, 0)], [0.021, 0.022, 0.026], "Ink", around=12)
    for k in range(-5, 6):
        x = k * 0.026
        h = 0.192 * math.sqrt(max(0, 1 - (x / 0.150) ** 2))
        if h > 0.03:
            p.tube([(x, 0.66 - h, 0.001), (x, 0.66 + h, 0.001)], 0.0026, "White", around=5)
    for k in range(-6, 7):
        y = k * 0.028
        w = 0.150 * math.sqrt(max(0, 1 - (y / 0.192) ** 2))
        if w > 0.03:
            p.tube([(-w, 0.66 + y, -0.001), (w, 0.66 + y, -0.001)], 0.0026, "White", around=5)
    return p.finish(0)


def tennis_ball(size):
    p = Cage("Ball")
    p.egg((0, 0, 0), (1, 1, 1), around=40, along=26, paint=lambda q, n, i, j: mix("#B8D92E", "#EAFB62", ease(0.5 + 0.5 * n.y)))
    seam = []
    for i in range(97):
        t = TAU * i / 96
        a, b = 0.44, 0.9
        v = V((a * math.cos(t) + (1 - a) * math.cos(3 * t), a * math.sin(t) - (1 - a) * math.sin(3 * t), 2 * math.sqrt(a * (1 - a)) * math.sin(2 * t))).normalized() * 1.0
        seam.append(tuple(v))
    p.tube(seam, 0.045, "White", around=8, caps=False)
    o = p.finish(1)
    o.scale = (size,) * 3
    return o


def tenis():
    lk.clear()
    rnd = random.Random(3)
    x, y = np.meshgrid(np.linspace(-34, 34, 520), np.linspace(-10, 60, 560))
    col = lambda c: np.array(vk.rgb(c))
    stripe = (np.floor((y + 40) / 2.6) % 2)[..., None]
    n = (0.5 + 0.5 * lk.cloudy(x * 0.7, y * 0.7, 2))[..., None]
    c = col("#58B848") * (1 - stripe) + col("#74CE56") * stripe
    c = c * (1 - 0.12 * n) + col("#A5E070") * 0.12 * n
    worn = np.exp(-((y + 0.2) / 1.3) ** 2) * np.exp(-(x / 2.2) ** 2)
    c = c * (1 - 0.30 * worn[..., None]) + col("#D8C47A") * 0.30 * worn[..., None]
    lk.sheet("Lawn", x, y, np.zeros_like(x), c)
    white = vk.material("White")
    def line(x0, x1, y0, y1):
        me = bpy.data.meshes.new("Line")
        me.from_pydata([(x0, y0, 0.006), (x1, y0, 0.006), (x1, y1, 0.006), (x0, y1, 0.006)], [], [(0, 1, 2, 3)])
        me.materials.append(white)
        bpy.context.scene.collection.objects.link(bpy.data.objects.new("Line", me))
    L = 0.075
    for a in (-4.1, 4.1):
        line(a - L / 2, a + L / 2, -0.6, 23.2)
    for b in (-0.6, 5.0, 17.6, 23.2):
        line(-4.1, 4.1, b - L / 2, b + L / 2)
    line(-L / 2, L / 2, 5.0, 17.6)
    # the net
    p = Cage("Net")
    for s in (-1, 1):
        lathe(p, [(0.055, 0), (0.055, 1.08), (0.075, 1.10), (0.06, 1.17), (0, 1.19)], at=(s * 5.0, 0, 0), n=14, paint=tone("#2F7D4E", 0.2, 0, 1))
    top = lambda a: 0.92 + 0.14 * (a / 5.0) ** 2
    q = [5.0 * (i / 20 - 1) for i in range(41)]
    p.rows([[(a, top(a) + d, z_) for a in q] for d, z_ in ((0, 0.018), (-0.075, 0.018), (-0.075, -0.018), (0, -0.018))], "White", around=False, cap0=False, cap1=False)
    p.tube([(a, top(a), 0) for a in q], 0.022, "White", around=8)
    for i in range(101):
        a = -5 + i * 0.1
        p.tube([(a, 0.02, 0), (a, top(a) - 0.05, 0)], 0.0042, "Ink", around=4)
    for k in range(9):
        p.tube([(a, 0.03 + (top(a) - 0.08) * k / 9, 0) for a in q], 0.0042, "Ink", around=4)
    at(p.finish(0), 0, 11.3, 0)
    # walls, a stand full of people on both sides, trees and a sky over it
    p = Cage("Walls")
    for a, b, wx, wy in ((0, 30, 26, 0.5), (-12.2, 12, 0.5, 38), (12.2, 12, 0.5, 38)):
        rounded(p, (a, 0.55, -b), (wx, 1.1, wy), 0.08, paint=lambda q_, nn, i, j: mix("#1F6E4C", "#2F9566", ease(0.3 + 0.6 * q_.y)))
    for r in range(7):
        rounded(p, (0, 1.0 + 0.42 * r, -(30.9 + 0.95 * r)), (30, 0.42 * 2, 0.95), 0.05, paint=lambda q_, nn, i, j: mix("#CDB79A", "#F4E6CC", ease(0.4 + 0.6 * nn.y)))
        for s in (-1, 1):
            rounded(p, (s * (13.0 + 0.95 * r), 1.0 + 0.42 * r, -12), (0.95, 0.84, 38), 0.05, paint=lambda q_, nn, i, j: mix("#CDB79A", "#F4E6CC", ease(0.4 + 0.6 * nn.y)))
    p.finish(0)
    who = []
    for i, c_ in enumerate((CORAL, SUN, SKY, "#FFFFFF", "#7B61FF", "#FF9DB8", TEAL)):
        skin, hair = rnd.choice(("#F6C9A0", "#E8AE80", "#A9714C", "#7B4B34")), rnd.choice(("#3A2A2E", "#6B4030", "#C98B3E", "#2A2230"))
        k = Cage("Fan%d" % i)
        lathe(k, [(0.23, 0), (0.25, 0.25), (0.17, 0.50), (0, 0.55)], n=12, paint=tone(c_, 0.15, 0, 0.5))
        k.egg((0, 0.72, 0), (0.19, 0.20, 0.19), around=12, along=8, paint=lambda q_, nn, i_, j_, skin=skin, hair=hair: vk.rgb(hair) if q_.y > 0.76 or q_.z < -0.05 else vk.rgb(skin))
        o = k.finish(1); o.location = (0, 0, -300); who.append(o)
    for r in range(7):
        for i in range(48):
            if rnd.random() < 0.86:
                lk.twin(rnd.choice(who), -14 + i * 0.6 + rnd.uniform(-0.1, 0.1), 30.9 + 0.95 * r, 1.42 + 0.42 * r, rnd.uniform(-15, 15), rnd.uniform(0.92, 1.08))
        for s in (-1, 1):
            for i in range(54):
                if rnd.random() < 0.86:
                    lk.twin(rnd.choice(who), s * (13.0 + 0.95 * r), -5 + i * 0.66, 1.42 + 0.42 * r, s * 80, rnd.uniform(0.92, 1.08))
    for i in range(34):
        grow(rnd.choice(("TreeRound", "Bush", "TreeRound")), -34 + i * 2.1, 42 + rnd.uniform(0, 5), 1.2, rnd.uniform(0, 360), rnd.uniform(1.5, 2.3))
    for i, (a, b, c_, k) in enumerate(((-9, 88, 24, 0.9), (13, 92, 30, 1.2), (2, 95, 40, 1.0))):
        grow(f"Cloud{i}", a, b, c_, 0, k)
    with figure():
        kid = lk.Kid("You", 3, shorts="#FFFFFF")
        shoes(kid, "#FFFFFF")
        kid.turn("Chest", "z", 13); kid.turn("Chest", "y", -18); kid.aim("Head", (0.26, 1, 0.22))
        kid.arm("R", (-0.72, 0.62, -0.20), (-0.34, 0.93, 0.10)); kid.arm("L", (0.62, 0.72, 0.42), (0.55, 0.80, 0.30))
        kid.leg("L", (0.42, -0.86, 0.30), (0.30, -0.80, -0.55)); kid.leg("R", (-0.30, -0.95, 0.10), (-0.42, -0.72, -0.62))
        kid.stand(Matrix.Translation((0.05, 0, 0.30)) @ Matrix.Rotation(math.radians(-12), 4, "Z") @ Matrix.Scale(1.10, 4))
        r = racket()
        h = kid.where("Hand.R")
        k = V((-0.42, 0.05, 0.90)).normalized()
        nrm = V((0.35, -1, 0.1)); nrm = (nrm - k * nrm.dot(k)).normalized()
        m = Matrix((k.cross(nrm), nrm * -1, k)).transposed() if False else Matrix((k.cross(-nrm), -nrm, k)).transposed()
        r.matrix_world = Matrix.Translation(h - k * 0.10) @ m.to_4x4() @ Matrix.Scale(1.28, 4)
        b = tennis_ball(0.145)
        b.matrix_world = Matrix.Translation((0.78, -0.75, 2.20)) @ Matrix.Rotation(0.7, 4, "X") @ Matrix.Rotation(0.5, 4, "Y") @ Matrix.Scale(0.145, 4)
    lk.world([(0.0, "#F1FBF4"), (0.12, "#C6ECF8"), (0.35, "#74C5F3"), (0.8, "#3A95E2")], 0.95)
    lk.sun((-0.55, -0.50, 0.70), 4.0, "#FFEBC4", 1.5)
    lk.haze("#D3EEF0", 20, 120, 0.45)
    lk.lamp("Fill", (2.6, -5.5, 2.4), 2.6, 60, "#FFF3E2", (0, 0, 1.2))
    lk.lamp("Low", (-0.6, -4.6, 1.5), 1.8, 120, "#FFE9DC", (0, 0, 1.8))
    view((0, 0, 1.18), 2.5, 0.75, 32)
    layers(wide=((0, -7.5, 2.6), (0, 6, 1.5), 40), exposure=0.02)


def dueli():
    sys.path.insert(0, os.path.join(ART, "blade"))
    import field
    pk = field.pk
    pk.clear()
    ps = field.make()
    gp = os.path.join(field.ART, "blade_ground.png")
    shown, floor = field.glowing(), field.glowing(gp if os.path.exists(gp) else None)
    for p in ps:
        ob = field.mesh_of(p)
        ob.data.materials.append(floor if p.name == "Ground" else shown)
        for q in ("visible_diffuse", "visible_glossy", "visible_shadow"):
            setattr(ob, q, False)
    field.sky()
    pk.sun(field.SUN, 2.6, "#FFE2B4", 3)
    with figure():
        up = dict(torso=(-4, 16, -6), head=(2, -10, 4), hand_r=(0.20, 1.30, 0.10), hand_l=(0.08, 1.20, 0.14), blade=(-0.62, 0.86, -0.10), edge=(-1, -0.3, 0.4), crouch=0.06, feet=((-0.20, 0.20), (0.20, -0.16)))
        pk.person("You", (0, 1.2, 0), 172, up, team="#2F6FE4", face=3)
    lk.lamp("Fill", (2.4, -3.5, 2.2), 2.4, 70, "#FFEFE2", (0, 1.2, 1.0))
    view((0, 1.2, 0.98), 2.0, 0.22, 42)
    layers(catch=0.012, wide=((0.86, -2.96, 1.52), (0.18, 0.2, 1.05), 48))


def volejboll():
    lk.clear()
    import look
    import beach
    kit = beach.kit
    kit.k.clear()
    made, tree = beach.scene()
    g = beach.write_map
    beach.write_map = None
    a = beach.ground_map(tree)
    beach.write_map = g
    a = beach.soften(a, 1)
    big = beach.soften(np.repeat(np.repeat(a, 2, 0), 2, 1), 2)
    shot, look.shot = look.shot, lambda *k, **kw: None
    beach.preview(made, big, only=("none",))
    look.shot = shot
    for o in bpy.data.objects:
        if o.type == "MESH" and not o.hide_render:
            for q in ("visible_diffuse", "visible_glossy", "visible_shadow"):
                setattr(o, q, False)
    for o in list(bpy.data.objects):
        if o.type == "LIGHT" or (o.type == "MESH" and o.hide_render):
            bpy.data.objects.remove(o)
    turned_round()
    z0 = beach.height(0, -2.2)
    with figure():
        kid = lk.Kid("Mate", 2)
        kid.turn("Chest", "z", 10); kid.turn("Chest", "x", -8); kid.aim("Head", (0.10, 1, 0.12))
        kid.arm("R", (-0.55, 0.80, -0.10), (-0.10, 0.98, 0.12)); kid.arm("L", (0.86, 0.36, 0.36), (0.74, 0.66, 0.20))
        kid.leg("L", (0.34, -0.92, 0.18), (0.20, -0.66, -0.72)); kid.leg("R", (-0.22, -0.97, 0.05), (-0.20, -0.60, -0.78))
        kid.stand(Matrix.Translation((0.06, 2.2, z0 + 0.42)) @ Matrix.Rotation(math.radians(-14), 4, "Z") @ Matrix.Scale(1.10, 4))
        bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=1, calc_uvs=True)
        me = bpy.context.object.data.copy(); bpy.data.objects.remove(bpy.context.object)
        for q in me.polygons:
            q.use_smooth = True
        b = bpy.data.objects.new("Volleyball", me); bpy.context.scene.collection.objects.link(b)
        m = bpy.data.materials.new("Volleyball"); m.use_nodes = True
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(kit.ART, "volley_ball.png"))
        n = m.node_tree.nodes["Principled BSDF"]; m.node_tree.links.new(t.outputs[0], n.inputs["Base Color"]); n.inputs["Roughness"].default_value = 0.45
        me.materials.append(m)
        h = kid.where("Hand.R")
        b.matrix_world = Matrix.Translation(h + V((-0.02, -0.02, 0.21))) @ Matrix.Rotation(0.6, 4, "X") @ Matrix.Rotation(0.4, 4, "Y") @ Matrix.Scale(0.205, 4)
    lk.world([(0, "#FFF3E0"), (0.3, "#D8EEFA"), (1, "#9CD0F2")], 0.85)
    lk.sun((-0.55, -0.55, 0.65), 3.4, "#FFE9C4", 2)
    lk.lamp("Fill", (2.6, -4.0, 2.4), 2.6, 70, "#FFF3E2", (0, 2.2, 1.2))
    view((0, 2.2, z0 + 1.27), 2.45, 0.20, 36)
    layers(catch=z0 + 0.01, wide=((0.6, -9.0, 2.6), (0.1, 0.6, 1.5), 40))


def lunapark():
    src = open(os.path.join(ART, "arcade", "looks", "patch.py"), encoding="utf-8").read()
    cut = src.index("# ------------------------------------------------------------------------------------------------ the patch")
    g = {"__file__": os.path.join(ART, "arcade", "looks", "patch.py"), "__name__": "patch"}
    exec(compile(src[:cut], "patch.py", "exec"), g)
    fair, rnd = g["fair"], random.Random(6)
    x, y = np.meshgrid(np.linspace(-40, 40, 420), np.linspace(-8, 90, 480))
    col = lambda c: np.array(vk.rgb(c))
    t = (0.5 + 0.5 * lk.cloudy(x * 0.35, y * 0.35, 7))[..., None]
    c = col("#58B34A") * (1 - t) + col("#97D858") * t
    lk.sheet("Lawn", x, y, 0.05 * lk.cloudy(x * 0.4, y * 0.4, 3) + 0.0 * x, c)
    fair.wheel(4.6, 62, 14)
    fair.carousel(-15, 34, 0.92)
    fair.tent(-3.6, 21, 3.2, 3.8, CORAL, 10, CREAM)
    fair.tent(4.4, 34, 3.0, 3.6, SUN, 0, None)
    fair.tent(13.5, 30, 3.2, 3.8, SKY, 0, None)
    for i in range(60):
        b = rnd.uniform(66, 84)
        grow(rnd.choice(("TreeRound", "PalmTall", "TreeRound", "Bush")), rnd.uniform(-30, 30), b, 0, rnd.uniform(0, 360), rnd.uniform(1.0, 1.7))
    for i in range(26):
        s = rnd.choice((-1, 1))
        grow(rnd.choice(("Bush", "BushFlower", "Bush")), s * rnd.uniform(2.6, 8), rnd.uniform(6, 14), 0, rnd.uniform(0, 360), rnd.uniform(0.7, 1.0))
    for i in range(90):
        a, b = rnd.uniform(-3.4, 3.4), rnd.uniform(-0.8, 8)
        if math.hypot(a, b) > 0.8:
            grow(rnd.choice(("FlowersA", "FlowersB", "Tuft", "Tuft", "GrassTall")), a, b, 0, rnd.uniform(0, 360), rnd.uniform(0.45, 0.75))
    for i, (a, b, c_, k) in enumerate(((-14, 86, 27, 1.0), (15, 90, 38, 1.2))):
        grow(f"Cloud{i}", a, b, c_, 0, k)
    at(g["hill"]("Hill", 3), 0, 0, 0.0, 0, 1.20)
    at(g["hill"]("Hill b", 5), -1.02, 1.5, 0.0, 0, 0.95); at(g["mole"]("Second", "open", "oh", hat="scarf", look_=(0.012, 0.006)), -1.02, 1.5, -0.06, 14, 0.95)
    at(g["hill"]("Hill c", 8), 1.02, 2.0, 0.0, 0, 0.95); at(g["mole"]("Third", "tight", "grin", hat="straw"), 1.02, 2.0, -0.02, -14, 0.95)
    with figure():
        at(g["mole"]("First", "open", "grin", hat="helmet", paws="up"), 0, 0, 0.10, -6, 1.26, lean=-4)
        # balloons he has caught hold of
        hand = V((0.60, -0.22, 1.02))
        for c_, a, b, z, k in ((SUN, 0.62, -0.05, 1.72, 0.30), (SKY, 0.93, 0.05, 1.56, 0.27)):
            o = lk.balloon(c_, k); o.location = (a, b, z); o.rotation_euler = (0, 0.12 * (a - 0.6) * 3, 0)
            s = Cage("String"); s.tube([(-hand.x, hand.z, -hand.y), (-(hand.x + a) / 2 - 0.03, (hand.z + z) / 2, -(hand.y + b) / 2), (-a, z - 0.01, -b)], 0.0042, "White", around=6); s.finish(0)
    lk.world([(0.0, "#FFF6E6"), (0.10, "#CFEEF9"), (0.32, "#7CCAF5"), (0.75, "#3C97E4")], 0.95)
    lk.sun((-0.50, -0.62, 0.66), 4.0, "#FFE6BE", 1.5)
    lk.haze("#D5EEF6", 16, 130, 0.5)
    lk.lamp("Fill", (2.4, -5.0, 2.0), 2.6, 60, "#FFF2E4", (0, 0, 0.9))
    view((0, 0, 0.98), 2.0, 0.25, 36)
    layers(wide=((0, -7.6, 1.7), (0, 0, 1.7), 34), exposure=0.05)


if __name__ == "__main__":
    globals()[NAME]()
