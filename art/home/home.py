"""The home screen's pictures (Blender 5.1, headless): for every game its world, its card and its character on the move, out of the games' own models.
    home.sh <game> world|card|loop [--part 1.0] [--samples 48] [--frames 0-7]      -> art/home/out/<game>_world.png, _card.png, loops/<game>_00.png ...
world  1920 x 1080: the place the cards stand in. All nine have one camera (34 degrees up and down, the horizon at 400 of 1080), so the row stands on every floor alike.
card   the card's picture without its character, on a sheet of 1400 x 1700 whose card is the window (250, 350) .. (1150, 1550)
loop   the character on the same sheet, a turn of its movement in so many pictures (LOOPS); its shadow is a layer of its own (_00s.png), cut to the card by pack.py
The sets and people are looks/cards.py's (the pictures the home screen was chosen from); what differs is here. Then pack.py makes the game's textures."""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "looks"))
import bpy  # noqa: E402
import cards as c  # noqa: E402
import lk  # noqa: E402
from lk import CORAL, CREAM, SKY, SUN, TAU, TEAL, Cage, Matrix, V, at, ease, grow, lathe, mix, rounded, tone, vk  # noqa: E402

ART = c.ART
GAME, WHAT = c.args[0], c.args[1]
PART, SAMPLES = c.opt("--part", 1.0), c.opt("--samples", 48)
OUT = os.path.join(HERE, "out")
os.makedirs(os.path.join(OUT, "loops"), exist_ok=True)
LOOPS = {"vrapo": 16, "vishu": 24, "pikturo": 24, "iks": 24, "boks": 28, "tenis": 24, "dueli": 24, "volejboll": 24, "lunapark": 24}
FOV, HORIZON = 34, 400
rad = math.radians
PINGS = ("vishu", "dueli")      # slow ones: half their turn, played to its end and back (so they need no more pictures to run evenly); all of it stands still at both ends
wave = lambda t, n=1, p=0.0: math.cos(TAU * n * t) if GAME in PINGS else math.sin(TAU * (n * t + p))


def look_out(eye, turn=0.0, fstop=2.0, far=4.8):
    """The one camera of all the worlds: turn: degrees to the right; far: where it is sharp."""
    down = math.atan((540 - HORIZON) / 540 * math.tan(rad(FOV / 2)))
    d = V((math.sin(rad(turn)) * math.cos(down), math.cos(rad(turn)) * math.cos(down), -math.sin(down)))
    cam = lk.camera(eye, V(eye) + d, FOV, 1920, 1080)
    cam.data.dof.use_dof = fstop > 0
    cam.data.dof.focus_distance, cam.data.dof.aperture_fstop = far, max(0.1, fstop)
    return cam


def gone(*starts):
    for o in list(bpy.data.objects):
        if o.name.startswith(starts):
            bpy.data.objects.remove(o)


def cut(which, *but):
    """Corners of the set for which which(x, y, z) says so, thrown away (sets that are one mesh)."""
    bpy.context.view_layer.update()
    for o in list(bpy.data.objects):
        if o.type != "MESH" or o.name.startswith(but) or not len(o.data.vertices):
            continue
        n = c.np
        P = n.empty(len(o.data.vertices) * 3)
        o.data.vertices.foreach_get("co", P)
        M = n.array(o.matrix_world)
        P = P.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
        w = which(P[:, 0], P[:, 1], P[:, 2])
        if w.any():
            import bmesh
            b = bmesh.new()
            b.from_mesh(o.data)
            b.verts.ensure_lookup_table()
            bmesh.ops.delete(b, geom=[b.verts[i] for i in n.nonzero(w)[0]], context="VERTS")
            b.to_mesh(o.data)
            b.free()
            print("NOTE cut", o.name, int(w.sum()))


BEACH = ("Sand", "Sea", "Bay", "Clouds", "Dome", "Lines", "Volley", "Catcher", "Mate", "Wash", "Foam")


def shorts(kid):
    """Their shorts gape in the middle when the legs move: the cloth there follows the hips instead of each leg (only in these pictures; art/volley/players.blend is as it was)."""
    o = kid.skin[0]
    slot = {i for i, q in enumerate(o.data.materials) if q.name.split(" ", 1)[-1].startswith(("Shorts", "Team"))}
    names = {g.index: g.name for g in o.vertex_groups}
    legs = {i for i, n in names.items() if n.startswith("UpperLeg")}
    hips = o.vertex_groups["Hips"]
    top = max(kid.bone("UpperLeg.L").bone.head_local.z, 0)
    on = {v for f in o.data.polygons if f.material_index in slot for v in f.vertices}
    of = lambda *names_: {v for f in o.data.polygons if o.data.materials[f.material_index].name.split(" ", 1)[-1].startswith(names_) for v in f.vertices}
    shirt = {v for v in of("Team") if o.data.vertices[v].co.z > top + 0.04}
    hem = min(o.data.vertices[v].co.z for v in shirt)
    for v in of("Shorts") - shirt:      # what is under the shirt: lower and further in, or its corner looks out when they bend
        q = o.data.vertices[v].co
        if q.z > hem:
            q.z = hem + (q.z - hem) * 0.10
            if q.z > hem + 0.002:
                q.x *= 0.88; q.y *= 0.88
    print("NOTE hem", round(hem, 3))
    n = 0
    for i in on:
        v = o.data.vertices[i]
        x, z = abs(v.co.x), v.co.z
        if z > top + 0.10:
            continue
        k = max(float(lk.smooth(0.012, 0.085, x)), float(lk.smooth(top, top + 0.05, z)))      # how much of the leg stays in it
        for g in v.groups:
            if g.group in legs and k < 1:
                w = g.weight
                o.vertex_groups[g.group].add([i], w * k, "REPLACE")
                hips.add([i], w * (1 - k), "ADD")
                n += 1
    print("NOTE shorts", n, "top", round(top, 3))


def shot(name, **k):
    s = bpy.context.scene
    s.render.image_settings.color_mode = "RGBA"
    s.render.film_transparent = k.pop("clear", False)
    lk.shoot(os.path.join(OUT, name + ".png"), k.pop("samples", SAMPLES), k.pop("part", PART), **k)


# ------------------------------------------------------------------------------------------------ where the cards stand

def world_vishu():
    sys.path.insert(0, os.path.join(ART, "dress"))
    import kit
    import room
    kit.clear()
    room.boutique()
    room.area("Upper left", (-7.0, -4.0, 5.0), 3.0, 200, (1.0, 0.95, 0.90), (-5.0, 3.2, 1.6))
    room.area("Upper right", (7.0, -4.0, 5.0), 3.0, 200, (1.0, 0.95, 0.90), (5.0, 3.2, 1.6))
    look_out((0, -10.6, 1.42), far=11.0, fstop=0.8)
    shot("vishu_world", exposure=0.10, bounces=7)


def world_pikturo():
    lk.clear()
    P = c.load("pal_pictures", "paint", "pictures.py")
    P.scene(SAMPLES, "#EAF4FF", 0.42)
    for o in [o for o in bpy.data.objects if o.type != "LIGHT"]:
        bpy.data.objects.remove(o)
    P.WALL = 5.0
    P.floor("#BFDDF3", 60)
    P.lights(2.1)
    # one great turn of every colour over the wall, as a child would do it: a rainbow, a sun, a wave
    arc = lambda r, x0, z0, a0, a1, n=9: [(x0 + math.cos(rad(a0 + (a1 - a0) * i / (n - 1))) * r, z0 + math.sin(rad(a0 + (a1 - a0) * i / (n - 1))) * r) for i in range(n)]
    for i, col in enumerate(("#FF5A4E", "#FFB52E", "#FFE04A", "#5CC96B", "#3E9CEB")):
        P.stroke("Bow", arc(5.9 - i * 0.62, -0.4, -0.7, 172 - i, 10 + i * 1.5, 11), col, 0.60, 0.10, 3 + i)
    # pots of paint standing about, so tall as a child
    sys.path.insert(0, os.path.join(ART, "dress"))
    import kit
    import studio
    b = kit.Piece("pots", "torso", "back")
    cream = kit.material("Cream paint", "#FFF6E6", rough=0.5, spec=0.35)
    for x, y, r, h, col, d in ((-5.3, 2.6, 0.62, 0.95, "#FF5A4E", True), (-6.7, 3.4, 0.55, 0.80, "#3E9CEB", False), (5.5, 2.7, 0.60, 0.90, "#FFC93C", False), (6.9, 3.5, 0.55, 1.05, "#7B61FF", True)):
        studio.pot(b, kit.Vector((x, y, 0)), r, h, col, cream, drip=False)
    b.finish(sharp=40)
    look_out((0, -8.2, 1.95), far=8.2, fstop=1.1)
    shot("pikturo_world")


def world_iks():
    lk.clear()
    P = c.load("pal_pictures", "paint", "pictures.py")
    P.scene(SAMPLES, "#F4FFFA", 0.42)
    for o in [o for o in bpy.data.objects if o.type != "LIGHT"]:
        bpy.data.objects.remove(o)
    P.WALL = 4.0
    P.floor("#BCD9CC", 60)
    P.lights(1.9)
    plain = lambda n, col, r=0.85: P.stuff(n, col, r, 0.0)
    me = bpy.data.meshes.new("Wall")      # the booth's mint wall over the white paper
    me.from_pydata([(-20, 3.9, 0.02), (20, 3.9, 0.02), (20, 3.9, 12), (-20, 3.9, 12)], [], [(0, 1, 2, 3)])
    o = bpy.data.objects.new("Wall", me); bpy.context.scene.collection.objects.link(o); me.materials.append(plain("Mint", "#86DCC3"))
    for s in (-1, 1):                     # its curtain drawn to both sides
        n, v = 420, []
        for i in range(n):
            u = i / (n - 1)
            x = s * (4.25 + u * 4.6)
            y = 2.2 + 0.17 * math.sin(u * 62) + 0.06 * math.sin(u * 131 + 1)
            v += [(x, y, 0.0), (x, y + 0.03 * math.sin(u * 30), 9.0)]
        me = bpy.data.meshes.new("Curtain"); me.from_pydata(v, [], [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(n - 1)])
        for q in me.polygons:
            q.use_smooth = True
        o = bpy.data.objects.new("Curtain", me); bpy.context.scene.collection.objects.link(o); me.materials.append(plain("Curtain", "#FFA22E", 0.7))
    P.WALL = 3.9
    for i, (x, z, k, a, col) in enumerate(((-2.55, 3.35, 0.80, 10, "#F0382E"), (2.45, 3.40, 0.86, -12, "#F0382E"), (0.75, 3.72, 0.50, 16, "#F0382E"), (-0.95, 3.66, 0.44, -8, "#F0382E"))):
        c.cross(P, x, z, k, col, a, y=3.80, seed=3 + 7 * i, wide=0.21)
    look_out((0, -7.0, 1.75), far=7.0, fstop=1.2)
    shot("iks_world")


def world_boks():
    sys.path.insert(0, os.path.join(ART, "boks"))
    sys.modules.pop("kit", None)
    import kit
    import scenes
    kit.clear()
    scenes.night()
    scenes.hide("rope near", "post near", "circle")
    c.turned_round()
    lk.lamp("Canvas", (0, -3.0, 6.0), 3.0, 260, "#FFE9CF", (0, 0.4, 0))
    look_out((0, -3.9, 1.18), far=4.4, fstop=1.8)
    shot("boks_world", exposure=0.15)


def clear_floor(eye, turn=0.0):
    """Nothing may stand on the floor nearer than the cards do (it would be drawn behind them): the band from the outer cards' feet down."""
    down = math.atan((540 - HORIZON) / 540 * math.tan(rad(FOV / 2)))
    f = 540 / math.tan(rad(FOV / 2))
    n = 0
    for o in list(bpy.data.objects):
        if o.type not in ("MESH", "CURVE"):
            continue
        b = [o.matrix_world @ V(q) for q in o.bound_box]
        lo, hi = [min(v[i] for v in b) for i in range(3)], [max(v[i] for v in b) for i in range(3)]
        if max(hi[0] - lo[0], hi[1] - lo[1]) > 9 or hi[2] - lo[2] < 0.02:
            continue
        p = V(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2])) - V(eye)
        a = rad(turn)
        x, y = p.x * math.cos(a) - p.y * math.sin(a), p.x * math.sin(a) + p.y * math.cos(a)
        ahead, up = y * math.cos(down) - p.z * math.sin(down), y * math.sin(down) + p.z * math.cos(down)
        if ahead < 0.3:
            continue
        sx, sy, w = 960 + f * x / ahead, 540 - f * up / ahead, f * (hi[0] - lo[0]) / 2 / ahead
        if sy > 588 and sx + w > 60 and sx - w < 1860:
            bpy.data.objects.remove(o)
            n += 1
    print("NOTE cleared", n)


def hooked(eye, turn=0.0, far=6.0, fstop=1.6, drop=(), more=None, exposure=0.05):
    """The card's own set without its people, seen by the worlds' camera."""
    def layers(**k):
        for o in list(c.FIG):
            bpy.data.objects.remove(o)
        gone(*drop)
        if more:
            more()
        bpy.context.view_layer.update()
        clear_floor(eye, turn)
        look_out(eye, turn, fstop, far)
        shot(GAME + "_world", exposure=k.get("exposure", exposure))
    c.layers = layers
    getattr(c, GAME)()


def world_vrapo():
    c.WIDER = 2.9
    hooked((0.2, -6.4, 1.75), -6.5, 6.4, 1.6, ("Log",))


def world_tenis():
    hooked((0, -7.8, 2.0), 0.0, 7.8, 1.4)


def world_dueli():
    sys.path.insert(0, os.path.join(ART, "blade"))
    import field
    old, eye = field.way, (0.86, -3.6, 1.05)

    def way(x, y):      # mown as far as the cards stand
        n = field.noise.noise(V((y * 0.5, x * 0.3, 2.0)))
        w = 0.52 * (y - eye[1]) + 1.3 + 0.5 * n
        return max(old(x, y), (1 - field.pk.ease(w - 0.5, w + 0.6, abs(x - 0.6))) * (1 - field.pk.ease(5.0 + n, 6.6 + n, y)))
    field.way = way
    hooked(eye, -3.0, 5.0, 1.8)


def world_volejboll():
    hooked((0.2, -4.2, 1.95), 0.0, 9.0, 1.4, (), lambda: cut(lambda x, y, z: y < 10.3, *BEACH[:-2], "Inland"))


def world_lunapark():
    def more():
        rnd = random.Random(9)
        for i in range(60):
            a, b = rnd.uniform(-7, 7), rnd.uniform(3.0, 6.5)
            grow(rnd.choice(("FlowersA", "FlowersB", "Tuft", "Tuft")), a, b, 0, rnd.uniform(0, 360), rnd.uniform(0.6, 0.95))
    hooked((0, -7.4, 1.55), -7.0, 7.4, 1.6, ("Hill", "Second", "Third", "First", "mole", "Mole", "FlowersA again", "FlowersB again", "Tuft again", "GrassTall again"), more)


# ------------------------------------------------------------------------------------------------ the cards and who moves in them

def blank(o):
    for p in o.rig.pose.bones:
        p.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


class Mover:
    """One turn of a movement: pose(t) for t 0 .. 1; what it makes anew for a picture is in self.made (thrown away before the next one)."""
    ground = 0.0
    exposure = 0.0
    keep = ("Ground", "Lawn", "Floor")      # (what throws its colour back at the figure)

    def __init__(self):
        self.made = []

    def fresh(self):
        for o in self.made:
            try:
                bpy.data.objects.remove(o)
            except ReferenceError:
                pass
        self.made = []

    def also(self, make):
        before = set(bpy.data.objects)
        out = make()
        self.made += [o for o in bpy.data.objects if o not in before and o.users_scene]      # (not the model it was made from)
        return out


def play(mover, scenery=()):
    """All the pictures of a loop; `scenery`: what was there before the mover came."""
    s = bpy.context.scene
    n = LOOPS[GAME]
    a, b = (int(q) for q in c.opt("--frames", f"0-{n - 1}").split("-"))
    floors = []
    for o in list(bpy.data.objects):      # the set out of the way
        if o in scenery and o.type in ("MESH", "CURVE") and not o.hide_render:
            if mover.keep and o.name.startswith(mover.keep):      # (it only throws its colour back: a little lower than the shadow's plane)
                o.visible_camera = False
                floors.append(o)
            else:
                o.hide_render = True
    hidden = {o for o in bpy.data.objects if o.hide_render or (o.type in ("MESH", "CURVE") and not o.visible_camera)}
    if not floors:
        me = bpy.data.meshes.new("Catcher")
        me.from_pydata([(-30, -30, mover.ground), (30, -30, mover.ground), (30, 30, mover.ground), (-30, 30, mover.ground)], [], [(0, 1, 2, 3)])
        o = bpy.data.objects.new("Catcher", me)
        s.collection.objects.link(o)
        o.hide_render = True
        floors.append(o)
        hidden.add(o)
    plane = floors[0].name.startswith("Catcher")

    def shadows(on):      # (the ground: a colour that shines on the figure, or what its shadow falls on)
        for o in floors:
            o.is_shadow_catcher, o.visible_camera = on, on
            if plane:
                o.hide_render = not on
    for i in range(a, b + 1):
        mover.fresh()
        mover.pose(0.5 * i / (n - 1) if GAME in PINGS else i / n)
        bpy.context.view_layer.update()
        figs = [o for o in bpy.data.objects if o.type in ("MESH", "CURVE") and o not in hidden and not o.hide_render]
        shadows(False)
        for o in figs:
            o.visible_camera = True
        shot(f"loops/{GAME}_{i:02d}", clear=True, exposure=mover.exposure)
        shadows(True)
        for o in figs:
            o.visible_camera = False
        shot(f"loops/{GAME}_{i:02d}s", clear=True, part=PART * 0.4, samples=24, exposure=mover.exposure)


def with_set(change, mover_class, view_=None):
    """The game's own set from looks/cards.py; `change` alters it; then the card's picture or its loop."""
    def layers(**k):
        for o in list(c.FIG):
            bpy.data.objects.remove(o)
        c.FIG.clear()
        for q in list(bpy.data.collections):      # (somebody taken away is fetched anew)
            if not q.objects:
                bpy.data.collections.remove(q)
        if change:
            change()
        if view_:
            bpy.data.objects.remove(bpy.context.scene.camera)
            view_()
        e = k.get("exposure", 0.0)
        if WHAT == "card":
            for o in bpy.data.objects:
                if o.type in ("MESH", "CURVE") and o.get("figure"):
                    o.hide_render = True
            shot(GAME + "_card", exposure=e)
        else:
            old = set(bpy.data.objects)
            m = mover_class()
            m.exposure = e
            play(m, old)
    c.layers = layers
    getattr(c, GAME)()


class Dino(Mover):
    def __init__(self):
        super().__init__()
        self.d = d = lk.Dino("Run", 0)
        with bpy.data.libraries.load(os.path.join(ART, "vrapo/vrapo.blend")) as (x, y):
            y.actions = ["Run"]
        d.rig.animation_data_create()
        d.rig.animation_data.action = y.actions[0]
        if y.actions[0].slots:
            d.rig.animation_data.action_slot = y.actions[0].slots[0]
        d.stand(Matrix.Translation((0.04, -0.30, 0.05)) @ Matrix.Rotation(rad(-14), 4, "Z") @ Matrix.Scale(1.16, 4))

    def pose(self, t):
        f = t * 16
        bpy.context.scene.frame_set(int(f), subframe=f - int(f))


def vrapo():
    def change():
        gone("Log", "Volcano", "Smoke")
        random.seed(2)
        grow("Cloud1", 7.5, 84, 17, 0, 1.15)
        grow("PalmTall", 3.1, 7.5, 0.1, 40, 1.05); grow("TreeFernTall", 3.6, 12.5, 0.2, 80, 1.1); grow("PalmTall", -3.9, 12.0, 0.2, 10, 1.15)
    with_set(change, Dino)


class Doll(Mover):
    keep = ()

    def __init__(self):
        super().__init__()
        sys.path.insert(0, os.path.join(ART, "dress"))
        self.dl = dl = c.load("dress_look", "dress", "look.py")
        items, colours = ["doll", "dollhair", "top_princess", "bottom_ballgown", "head_tiara"], {"dollhair": "#5C3829", "top_princess": "#F06FA6", "bottom_ballgown": "#F58ABB"}
        before = set(bpy.data.objects)
        dl._build(["@" + i for i in items])
        self.obs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
        for o in self.obs:
            for i in items:
                if o.name.startswith(i) and i != "doll":
                    o["item"] = i
        dl.tint(colours)
        for o in self.obs:
            o.hide_render = True
        self.low = None

    def pose(self, t):
        dl = self.dl
        yaw = rad(15 * wave(t))
        j = dl.ties.person(doll=True, lu=0.62 + 0.10 * wave(t, 1, 0.25), lf=1.00 + 0.10 * wave(t, 1, 0.15), ru=2.20 + 0.10 * wave(t, 2), rf=2.68 + 0.26 * wave(t, 2, -0.08), lean=0.05 * wave(t, 1, 0.1))
        M = dl.ties.bones(dl.ties.turned(j, yaw), yaw=yaw, wide_s=0.335, wide_h=0.215, head_scale=dl.ties.DOLL_HEAD)
        face = ("open", "grin") if t < 0.47 else ("shut", "grin")
        for o in self.obs:
            if o.name.startswith("body for") or (o.get("shows") and o.name not in ("doll.eyes " + face[0], "doll.mouth " + face[1])):
                continue
            q = dl.pose(o, M)
            q.hide_render = False
            self.made.append(q)
        if self.low is None:
            self.low = min(v.co.z for q in self.made for v in q.data.vertices)
        for q in self.made:
            q.matrix_world = Matrix.Translation((0, 0, 0.17 - self.low))


def vishu():
    """The stand before the arch, close by."""
    if WHAT == "card":
        sys.path.insert(0, os.path.join(ART, "dress"))
        import kit
        import room
        kit.clear()
        room.boutique()
        c.view((0, 0, 1.86), 4.25, 0.35, 24)
        shot("vishu_card", exposure=0.12, bounces=7)
        return
    lk.clear()
    c.studio("#FFEFF3", 0.80, 0.85)
    m = Doll()
    m.ground = 0.17
    c.view((0, 0, 1.86), 4.25, 0.35, 24)
    play(m)


class Pal(Mover):
    keep = ("Floor",)

    def __init__(self, P, p):
        super().__init__()
        self.P, self.p = P, p
        for o in bpy.data.objects:
            if o.name.startswith("Holds still"):
                o.hide_render = False

    def pose(self, t):
        hop = abs(math.sin(math.pi * 2 * t))
        self.p.pose(right=34 + 20 * wave(t, 2), left=48 - 18 * wave(t, 2, 0.12), bend_right=22 + 10 * wave(t, 2, 0.2), bend_left=16, hair=-18 + 12 * wave(t, 2, -0.12), lean=-17 + 4 * wave(t), legs=(26 * wave(t, 1, 0.25), -26 * wave(t, 1, 0.25)),
                    splay=8, turn=-8 + 8 * wave(t), at=(0.18, 0.0, 0.10 + 0.13 * hop), face="open,grin" if not 0.80 < t < 0.88 else "shut,grin", nod=-6, size=1.12)


def pikturo():
    lk.clear()
    P = c.load("pal_pictures", "paint", "pictures.py")
    p = P.scene(SAMPLES, "#FFF3DC", 0.55)
    P.floor("#FFD056")
    P.lights(1.35)
    p.paint(P.CORAL)
    # what it has painted stays on the wall: a big loop that ends over its head
    before = set(bpy.data.objects)
    P.stroke("Stroke", [(-0.66, 0.62), (-0.66, 1.20), (-0.40, 1.72), (0.12, 1.92), (0.60, 1.66), (0.66, 1.16)], P.CORAL, 0.27, 0.16, 4)
    P.stroke("Stroke 2", [(-0.42, 0.66), (-0.40, 1.10), (-0.22, 1.42), (0.12, 1.56), (0.36, 1.38), (0.42, 1.08)], "#3E9CEB", 0.21, 0.16, 8)
    P.drops((0.56, P.WALL - 0.02, 1.96), P.CORAL, 3, 4, 0.040, 0.10)
    drawn = [o for o in bpy.data.objects if o not in before]
    bpy.data.objects.remove(bpy.context.scene.camera)
    c.view((0.0, 0, 0.98), 2.02, 0.25)
    if WHAT == "card":
        for o in bpy.data.objects:
            if o.type == "MESH" and o.parent == p.rig:
                o.hide_render = True
        shot("pikturo_card")
        return
    m = Pal(P, p)
    play(m, {o for o in bpy.data.objects if o.name.startswith("Floor")} | set(drawn))


class Two(Mover):
    """Both of them bend out of the way of what comes down."""
    keep = ("Floor",)

    def __init__(self):
        super().__init__()
        self.a, self.b = lk.Kid("Drita", 3, shirt="#FFC93C", shorts="#3C7DD2"), lk.Kid("Luan", 3, shirt="#7B61FF", shorts="#FFF6E3")
        c.shoes(self.a, "#3C7DD2"); c.shoes(self.b, "#FFB52E")
        shorts(self.a); shorts(self.b)

    def pose(self, t):
        a, b = self.a, self.b
        k, q = wave(t), wave(t, 1, 0.22)
        d = 0.5 + 0.5 * wave(t, 2, 0.0)
        blank(a); blank(b)
        a.turn("Chest", "z", 10 + 9 * k); a.aim("Head", (-0.10 - 0.10 * k, 1, 0.06))
        a.arm("L", (0.80, 0.55 + 0.22 * q, 0.1), (0.46, 0.88, 0.1)); a.arm("R", (-0.92, 0.22 - 0.35 * q, 0.15), (-0.58, 0.80 - 0.30 * q, 0.25))
        a.leg("L", (0.13 + 0.05 * k, -0.98, 0.10), (0.16 - 0.05 * k, -0.98, -0.10)); a.leg("R", (-0.11 + 0.05 * k, -0.98, 0.05), (-0.16 - 0.05 * k, -0.98, -0.05))
        a.stand(Matrix.Translation((-0.44 + 0.05 * k, 0.10, 0.02 + 0.035 * d)) @ Matrix.Rotation(rad(8), 4, "Z") @ Matrix.Scale(1.08, 4))
        b.turn("Chest", "z", -16 + 12 * k); b.aim("Head", (0.22 - 0.14 * k, 1, 0.06))
        b.arm("L", (0.94, 0.02 + 0.40 * q, 0.2), (0.84, 0.52 + 0.20 * q, 0.1)); b.arm("R", (-0.66, 0.62 - 0.25 * q, 0.35), (-0.20, 0.96, 0.2))
        b.leg("L", (0.13 - 0.05 * k, -0.98, 0.10), (0.16 + 0.03 * k, -0.98, -0.10)); b.leg("R", (-0.10 - 0.05 * k, -0.98, 0.05), (-0.13, -0.99, -0.05))
        b.stand(Matrix.Translation((0.42 + 0.06 * k, -0.10, 0.02 + 0.035 * (1 - d))) @ Matrix.Rotation(rad(-10), 4, "Z") @ Matrix.Scale(1.10, 4))


def iks():
    def change():
        for o in list(bpy.data.objects):
            if o.name.startswith("X"):
                o.hide_render = WHAT == "loop"
    with_set(change, Two)


class Boxer(Mover):
    keep = ("Canvas", "canvas")

    def __init__(self):
        super().__init__()
        import scenes
        self.scenes = scenes

    def pose(self, t):
        def punch(t0, w=0.36):
            u = ((t - t0) % 1.0) / w
            return ease(math.sin(math.pi * u) * 1.15) if u < 1 else 0.0
        l, r = punch(0.02), punch(0.52)
        g = lambda s, p: (s * (0.30 - 0.06 * p), 0.98 - 0.17 * p, 0.42 + 1.06 * p, -58 + 74 * p, -s * (8 + 18 * p))
        bob = 0.018 * wave(t, 2, 0.1)
        self.also(lambda: self.scenes.put("You", (0.02 * wave(t), bob * 0, 0), 9 * (l - r), (g(1, l), g(-1, r)), head=(-3 + 4 * (l + r), 5 * (r - l), 4 * (l - r)), lean=0.06 * (l - r), look=4 if l + r > 0.35 else 0))


def boks():
    def view_():
        c.view((0, 0, 0.84), 1.80, 0.02, 34)
    with_set(None, Boxer, view_)


class Tennis(Mover):
    """The ball kept up on the racket."""

    def __init__(self):
        super().__init__()
        self.k = lk.Kid("You", 3, shorts="#FFFFFF")
        c.shoes(self.k, "#FFFFFF")
        shorts(self.k)
        self.r, self.b = c.racket(), c.tennis_ball(0.105)

    def pose(self, t):
        kid = self.k
        blank(kid)
        hit = math.exp(-((min(t, 1 - t)) / 0.10) ** 2)      # (it is hit at t 0)
        up = 4 * t * (1 - t)
        kid.turn("Chest", "z", 5 + 2 * wave(t)); kid.turn("Chest", "x", 3 - 4 * hit); kid.aim("Head", (-0.20, 1, 0.10 - 0.20 * up))
        lift = 0.16 * hit
        kid.arm("R", (-0.62, -0.42 + lift, 0.55), (-0.42, 0.10 + 1.5 * lift, 0.95)); kid.arm("L", (0.86, -0.10 + 0.12 * up, 0.25), (0.62, 0.55 + 0.15 * up, 0.45))
        dip = 0.055 * hit
        kid.leg("L", (0.12, -0.98, 0.10 + 2 * dip), (0.14, -0.98, -0.10 - 2 * dip)); kid.leg("R", (-0.12, -0.98, 0.10 + 2 * dip), (-0.14, -0.98, -0.12 - 2 * dip))
        kid.stand(Matrix.Translation((0.20, 0.0, 0.02 - 0.03 * hit)) @ Matrix.Rotation(rad(-10), 4, "Z") @ Matrix.Scale(1.24, 4))
        h = kid.where("Hand.R")
        k = V((-0.34, -0.74, 0.40 + 0.5 * lift)).normalized()
        n = V((0.10, -0.42, 0.90)); n = (n - k * n.dot(k)).normalized()
        m = Matrix((k.cross(-n), -n, k)).transposed()
        self.r.matrix_world = Matrix.Translation(h - k * 0.10) @ m.to_4x4() @ Matrix.Scale(1.34, 4)
        if t == 0 or not hasattr(self, "spot"):
            self.spot = self.r.matrix_world @ V((0, 0, 0.66))
            if t != 0:      # (a loop begun in its middle: where the ball is hit)
                self.pose(0.0)
                self.pose(t)
                return
        self.b.matrix_world = Matrix.Translation(self.spot + V((0.0, 0.0, 0.10 + 0.92 * up))) @ Matrix.Rotation(TAU * t, 4, "X") @ Matrix.Rotation(0.5, 4, "Y") @ Matrix.Scale(0.105, 4)


def tenis():
    def view_():
        c.view((0, 0, 1.16), 2.5, 0.60, 32)
    with_set(None, Tennis, view_)


class Sword(Mover):
    ground = 0.012
    keep = ()

    def __init__(self):
        super().__init__()
        import field
        self.pk = field.pk

    def pose(self, t):
        k, q = wave(t), wave(t, 1, 0.25)
        self.also(lambda: self.pk.person("You", (0, 1.2, 0), 172 + 5 * k, dict(torso=(-3 + 2 * q, 14 - 8 * k, -5 - 4 * k), head=(2, -9 + 7 * k, 3), hand_r=(0.20 - 0.10 * k, 1.27 + 0.04 * q, 0.14), hand_l=(-0.36, 0.80 + 0.03 * q, 0.10),
                  blade=(-0.62 + 0.52 * k, 0.86 + 0.06 * abs(k), -0.10 + 0.10 * q), edge=(-1, -0.3, 0.4), crouch=0.05 + 0.018 * q, feet=((-0.20, 0.20), (0.20, -0.16))), team="#2F6FE4", face=3))


def dueli():
    with_set(None, Sword)


class Ball(Mover):
    """The ball put up again and again over the head."""
    keep = ()

    def __init__(self):
        super().__init__()
        import beach
        self.z = beach.height(0, -2.2)
        self.ground = self.z + 0.01
        self.k = lk.Kid("Mate", 3)
        shorts(self.k)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=1, calc_uvs=True)
        me = bpy.context.object.data.copy(); bpy.data.objects.remove(bpy.context.object)
        for q in me.polygons:
            q.use_smooth = True
        self.b = b = bpy.data.objects.new("Volleyball", me); bpy.context.scene.collection.objects.link(b)
        m = bpy.data.materials.new("Volleyball"); m.use_nodes = True
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(beach.kit.ART, "volley_ball.png"))
        n = m.node_tree.nodes["Principled BSDF"]; m.node_tree.links.new(t.outputs[0], n.inputs["Base Color"]); n.inputs["Roughness"].default_value = 0.45
        me.materials.append(m)

    def pose(self, t):
        kid = self.k
        blank(kid)
        hit = math.exp(-((min(t, 1 - t)) / 0.11) ** 2)
        up = 4 * t * (1 - t)
        kid.turn("Chest", "x", -4 - 2 * hit); kid.turn("Chest", "z", 2 * wave(t)); kid.aim("Head", (0.02, 1, -0.16 - 0.10 * up))
        o = 0.10 * hit
        kid.arm("R", (-0.66 + o, 0.70 + o, 0.42), (-0.20 + o, 0.98, 0.10)); kid.arm("L", (0.66 - o, 0.70 + o, 0.42), (0.20 - o, 0.98, 0.10))
        d = 0.16 * (1 - hit) * (0.35 + 0.65 * (1 - up))
        kid.leg("L", (0.12, -0.98, 0.10 + 1.6 * d), (0.13, -0.98, -0.10 - 1.6 * d)); kid.leg("R", (-0.12, -0.98, 0.10 + 1.6 * d), (-0.13, -0.98, -0.10 - 1.6 * d))
        kid.stand(Matrix.Translation((0.0, 2.2, self.z + 0.02 + 0.035 * hit - 0.10 * d)) @ Matrix.Rotation(rad(-6), 4, "Z") @ Matrix.Scale(1.14, 4))
        if not hasattr(self, "spot"):
            if t != 0:
                self.pose(0.0)
                return self.pose(t)
            self.spot = (kid.where("Hand.R") + kid.where("Hand.L")) / 2 + V((0, 0, 0.17))
        self.b.matrix_world = Matrix.Translation(self.spot + V((0, 0, 0.46 * up))) @ Matrix.Rotation(0.6 + TAU * t, 4, "X") @ Matrix.Rotation(0.4, 4, "Y") @ Matrix.Scale(0.205, 4)


def volejboll():
    import beach

    def view_():
        c.view((0, 2.2, beach.height(0, -2.2) + 1.16), 2.42, 0.20, 36)
    def change():
        import numpy as np
        mid = []

        def find(x, y, z):      # the parasol right behind: it would be a hat
            w = (np.abs(x) < 2.0) & (z > 1.7) & (y < 30) & (y > 3)
            if w.any():
                mid.append((x[w].mean(), y[w].mean()))
            return np.zeros(len(x), bool)
        cut(find, *BEACH)
        for a, b in mid:
            print("NOTE parasol", a, b)
            cut(lambda x, y, z: (np.hypot(x - a, y - b) < 2.4) & (z > 1.12) | (np.hypot(x - a, y - b) < 0.35), *BEACH)
    with_set(change, Ball, view_)


class Ride(Mover):
    """The two of them in the front car, coming down at us."""
    keep = ("Lawn", "Rail", "Spine", "Ties")

    def __init__(self, g):
        super().__init__()
        self.g = g
        self.tub = g["car"]("#3E9CEB")
        m = next(q for q in self.tub.data.materials if q.name.startswith("Painted")).copy()
        m.name = "Car paint"
        n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
        n.inputs["Roughness"].default_value, n.inputs["Coat Weight"].default_value = 0.35, 0.5
        self.tub.data.materials[next(i for i, q in enumerate(self.tub.data.materials) if q.name.startswith("Painted"))] = m
        self.kid, self.d = lk.Kid("You", 3), lk.Dino("Cheer", 12)
        self.balls = [lk.balloon(q) for q in (SUN, CORAL)]
        self.basis = {p.name: p.matrix_basis.copy() for p in self.d.rig.pose.bones}

    def pose(self, t):
        g, kid, d = self.g, self.kid, self.d
        rock = Matrix.Translation((0, 0, 0.03 * wave(t, 2))) @ Matrix.Rotation(rad(2.6 * wave(t)), 4, "Y") @ Matrix.Rotation(rad(1.6 * wave(t, 2, 0.2)), 4, "X")
        car = g["frame"](g["S"], z=0.17) @ rock
        self.tub.matrix_world = car
        round_ = Matrix.Rotation(math.pi, 4, "Z")
        blank(kid)
        a, b = wave(t, 2), wave(t, 2, 0.25)
        kid.aim("Chest", (0.03 + 0.05 * wave(t), 1, -0.08)); kid.aim("Head", (0.05 + 0.07 * wave(t, 1, 0.1), 1, 0.02))
        kid.arm("L", (0.62 + 0.10 * a, 0.72, 0.25), (0.40 + 0.22 * a, 0.95, 0.25)); kid.arm("R", (-0.62 + 0.10 * b, 0.72, 0.25), (-0.40 + 0.22 * b, 0.95, 0.25))
        kid.stand(car @ Matrix.Translation((-0.42, 0.05, 0.16)) @ round_ @ Matrix.Scale(1.10, 4))
        for p in d.rig.pose.bones:
            p.matrix_basis = self.basis[p.name]
        bpy.context.view_layer.update()
        d.aim("UpperArm.L", (0.60, 0.76 + 0.12 * b, 0.25)); d.aim("Hand.L", (0.38, 1.0, 0.25)); d.aim("UpperArm.R", (-0.66, 0.70 + 0.12 * a, 0.25)); d.aim("Hand.R", (-0.42, 0.98, 0.25))
        d.stand(car @ Matrix.Translation((0.42, 0.05, 0.26 + 0.02 * a)) @ Matrix.Rotation(rad(3 * wave(t, 1, 0.3)), 4, "Y") @ round_ @ Matrix.Scale(0.74, 4))
        # two balloons tied to the car's nose
        for i, (o, x, z, k) in enumerate(zip(self.balls, (-1.02, 1.04), (1.72, 1.60), (0.30, 0.28))):
            tie = car @ V(((-0.72, 0.72)[i], 0.86, 0.60))
            top = car.translation + V((-x + 0.07 * wave(t, 1, 0.2 * i), -0.75, z + 0.03 * wave(t, 2, 0.3 * i)))
            o.matrix_world = Matrix.Translation(top) @ Matrix.Rotation(rad(5 * wave(t, 1, 0.2 * i)), 4, "Y") @ Matrix.Scale(k / 2, 4)
            s = Cage("String"); mid = (tie + top) / 2 + V((0.03 * wave(t), 0, -0.05)); s.tube([tuple(vk.back(q)) for q in (tie, mid, top)], 0.006, "White", around=6, caps=False)
            self.made.append(s.finish(1))


def lunapark():
    src = open(os.path.join(ART, "arcade", "looks", "ride.py"), encoding="utf-8").read()
    a, b = src.index("WAY = ["), src.index("RAIL, SPINE, POST")
    z = src.index("CAR = S0")
    g = {"lk": lk, "math": math, "np": c.np, "bpy": bpy, "V": V, "Matrix": Matrix, "Cage": Cage, "vk": vk, "mix": mix, "ease": ease, "TAU": TAU, "CREAM": CREAM, "CORAL": CORAL, "rounded": rounded, "land": lambda x, y: 0.0}

    def change():
        gone("Hill", "First", "Second", "Third", "mole", "Mole", "String", "Balloon", "FlowersA again", "FlowersB again", "Tuft again", "GrassTall again")
        code = src[a:b] + src[b:z]
        way = "WAY = [(26, 58, 15), (20, 50, 14.6), (11, 42, 13.0), (4.5, 33, 10.6), (1.0, 24, 7.6), (0.1, 15, 4.9), (0.0, 7, 3.2), (0.0, 0, 2.35), (0.0, -7, 2.0), (0.0, -16, 1.9)]\n"
        code = way + code[code.index("\n", code.index("WAY = [")) + 1:]
        code = code.replace("S0 = next(L[i] for i, p in enumerate(fine) if p.y >= 0)", "S0 = next(L[i] for i, p in enumerate(fine) if p.y <= 0)")
        exec(compile(code, "ride.py", "exec"), g)
        g["S"] = g["S0"]
    with_set(change, lambda: Ride(g), lambda: c.view((0, 0, 3.28), 2.60, 0.42, 34))


if WHAT == "world":
    globals()["world_" + GAME]()
else:
    globals()[GAME]()
